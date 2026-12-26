using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class RankRun
{
    public const int BatchChunks = 4;

    private readonly Lock _lock = new();
    private readonly RankRequest _request;
    private readonly List<Entry> _entries;
    private readonly List<RankStageReport> _reports = [];
    private readonly Queue<Entry> _waiting = new();
    private List<Entry> _inStage = [];
    private TaskCompletionSource _added = NewSignal();
    private int _unfinished;
    private long _fights;
    private long _expectedFights;
    private long _fullFights;
    private long _expectedFullFights;

    public RankRun(RankRequest request)
    {
        if (request.Options.Stages.Count == 0) throw new SimEngineException("A ranking needs at least one stage.");
        if (request.Candidates.GroupBy(c => c.Id).FirstOrDefault(g => g.Skip(1).Any()) is { } repeated)
        {
            throw new SimEngineException($"Two candidates have the ID {repeated.Key}.");
        }
        _request = request;
        _entries = [new Entry(0, null), .. request.Candidates.Select((c, i) => new Entry(i + 1, c))];
        _expectedFullFights = (1L + Math.Clamp(request.Options.FullResults, 0, request.Candidates.Count)) * request.Settings.Iterations;
        Begin(1, _entries);
    }

    public int Stage { get; private set; }

    public bool StagesDone { get; private set; }

    public RankProgress Progress
    {
        get
        {
            lock (_lock)
            {
                var stages = _request.Options.Stages.Count;
                return StagesDone || Stage == stages
                    ? new RankProgress(stages, stages, _fights + _fullFights, _expectedFights + _expectedFullFights, CandidatesLeft)
                    : new RankProgress(Stage, stages, _fights, _expectedFights, CandidatesLeft);
            }
        }
    }

    public IReadOnlyList<RankWork> Take(int runners)
    {
        lock (_lock)
        {
            var share = (_waiting.Count + runners - 1) / runners;
            var batch = new List<RankWork>();
            var chunks = 0;
            while (batch.Count < share && chunks < BatchChunks && _waiting.TryDequeue(out var entry))
            {
                chunks += Give(entry, BatchChunks - chunks, batch);
            }
            if (batch.Count == 0 && _inStage.Where(e => e.ChunksToGive > 0).MaxBy(e => e.ChunksToGive) is { } shared) Give(shared, BatchChunks, batch);
            return batch;
        }
    }

    private int Give(Entry entry, int most, List<RankWork> batch)
    {
        var chunks = (int)Math.Clamp(entry.ChunksToGive, 1, most);
        batch.Add(new RankWork(entry.Index, entry.Candidate, Stage, entry.NextChunk, chunks));
        entry.NextChunk += chunks;
        return chunks;
    }

    public void Add(IReadOnlyList<RankWorkResult> results)
    {
        lock (_lock)
        {
            foreach (var (index, firstChunk, chunks) in results)
            {
                var entry = _entries[index];
                if (entry.Ended) continue;
                for (var i = 0; i < chunks.Count; i++) entry.Early[firstChunk + i] = chunks[i];
                MergeInOrder(entry);
            }
            _added.TrySetResult();
            _added = NewSignal();
        }
    }

    private void MergeInOrder(Entry entry)
    {
        var before = entry.Moments.Fights.Count;
        while (!entry.Ended && entry.Early.Remove(entry.MergedChunks, out var chunk))
        {
            entry.Moments = entry.Moments.Merge(chunk);
            entry.MergedChunks++;
            entry.Ended = CurrentStage.Ends(entry.Moments);
        }
        _fights += entry.Moments.Fights.Count - before;
        var expected = CurrentStage.ExpectedFights(entry.Moments);
        _expectedFights += expected - entry.ExpectedFights;
        entry.ExpectedFights = expected;
        if (entry.Ended)
        {
            entry.Early.Clear();
            entry.NextChunk = entry.MergedChunks;
            _unfinished--;
        }
        else if (entry.NextChunk == entry.MergedChunks) _waiting.Enqueue(entry);
    }

    private Task? WaitForAdded()
    {
        lock (_lock) return _unfinished > 0 ? _added.Task : null;
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void EndStage()
    {
        lock (_lock)
        {
            if (StagesDone || _unfinished > 0) throw new InvalidOperationException($"Stage {Stage} has {_unfinished} candidates with fights to run.");
            var leader = Ranked(_inStage).First();
            var candidates = _inStage.Where(e => e.Candidate != null).ToList();
            var reached = CurrentStage.SurvivorsReach == RankReach.Base ? _entries[0] : leader;
            var kept = Ranked(candidates.Where(e => Reaches(e, reached))).ToList();
            var survivors = kept.Take(CurrentStage.MostSurvivors).ToList();
            _reports.Add(new RankStageReport(candidates.Count, survivors.Count, kept.Count > survivors.Count, _fights));
            if (Stage < _request.Options.Stages.Count && survivors.Count > 0) Begin(Stage + 1, [_entries[0], .. survivors]);
            else StagesDone = true;
        }
    }

    public async Task RunStagesAsync(int runners, Func<int, IReadOnlyList<RankWork>, CancellationToken, Task<IReadOnlyList<RankWorkResult>>> sims,
        IProgress<RankProgress>? progress, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        while (!StagesDone)
        {
            ct.ThrowIfCancellationRequested();
            await Task.WhenAll(Enumerable.Range(0, Math.Max(1, runners)).Select(RunAsync));
            ct.ThrowIfCancellationRequested();
            EndStage();
        }

        async Task RunAsync(int runner)
        {
            try
            {
                while (true)
                {
                    stop.Token.ThrowIfCancellationRequested();
                    var added = WaitForAdded();
                    if (added == null) return;
                    var batch = Take(Math.Max(1, runners));
                    if (batch.Count == 0)
                    {
                        await added.WaitAsync(stop.Token);
                        continue;
                    }
                    Add(await sims(runner, batch, stop.Token));
                    Report(progress);
                }
            }
            catch
            {
                await stop.CancelAsync();
                throw;
            }
        }
    }

    public async Task<RankResult> FinishAsync(Func<SimcProfile, IProgress<SimProgress>, Task<SimResult>> simulate, IProgress<RankProgress>? progress)
    {
        var rows = Rows();
        var best = rows.Take(_request.Options.FullResults).ToList();
        _expectedFullFights = (1L + best.Count) * _request.Settings.Iterations;
        var results = new List<RankedResult>();
        foreach (var entry in best.Prepend(_entries[0]))
        {
            var before = _fullFights;
            var result = await simulate(RankSims.ProfileOf(_request.Base, entry.Candidate), new FullProgress(completed => FullFights(before + completed, progress)));
            _expectedFullFights += result.Iterations - _request.Settings.Iterations;
            FullFights(before + result.Iterations, progress);
            results.Add(new RankedResult(entry.Candidate?.Id, result));
        }
        return new RankResult(_entries[0].Row, rows.Select(e => e.Row).ToList(), _reports, results);
    }

    private int CandidatesLeft => _unfinished - (_entries[0].Ended ? 0 : 1);

    private RankStage CurrentStage => _request.Options.Stages[Stage - 1];

    private bool LowerFirst => _request.Options.Measure == RankMeasure.Ehrps;

    private void Begin(int stage, List<Entry> entries)
    {
        Stage = stage;
        _inStage = entries;
        _fights = _expectedFights = 0;
        foreach (var entry in entries)
        {
            entry.LastStage = stage;
            entry.ExpectedFights = CurrentStage.ExpectedFights(entry.Moments);
            _expectedFights += entry.ExpectedFights - entry.Moments.Fights.Count;
            entry.Ended = CurrentStage.Ends(entry.Moments);
            if (entry.Ended) continue;
            _waiting.Enqueue(entry);
            _unfinished++;
        }
    }

    private List<Entry> Rows() =>
        _entries.Skip(1).GroupBy(e => e.LastStage).OrderByDescending(g => g.Key).SelectMany(Ranked).ToList();

    private IEnumerable<Entry> Ranked(IEnumerable<Entry> entries) =>
        (LowerFirst ? entries.OrderBy(e => e.Mean) : entries.OrderByDescending(e => e.Mean)).ThenBy(e => e.Index);

    private bool Reaches(Entry entry, Entry reached) => LowerFirst
        ? entry.Mean - entry.Margin <= reached.Mean + reached.Margin
        : entry.Mean + entry.Margin >= reached.Mean - reached.Margin;

    private void Report(IProgress<RankProgress>? progress)
    {
        if (progress == null) return;
        lock (_lock) progress.Report(Progress);
    }

    private void FullFights(long fights, IProgress<RankProgress>? progress)
    {
        lock (_lock)
        {
            _fullFights = fights;
            Report(progress);
        }
    }

    private sealed class Entry(int index, RankCandidate? candidate)
    {
        public int Index { get; } = index;
        public RankCandidate? Candidate { get; } = candidate;
        public TargetErrorMoments Moments { get; set; }
        public Dictionary<int, TargetErrorMoments> Early { get; } = [];
        public int MergedChunks { get; set; }
        public int NextChunk { get; set; }
        public bool Ended { get; set; }
        public long ExpectedFights { get; set; }
        public int LastStage { get; set; }

        public long ChunksToGive => Ended ? 0 : (ExpectedFights + RankSims.ChunkFights - 1) / RankSims.ChunkFights - NextChunk;

        public double Mean => Moments.Fights.Mean;
        public double Margin => Moments.Fights.Margin;
        public RankRow Row => new(Candidate?.Id, Mean, Margin, (int)Moments.Fights.Count, LastStage);
    }

    private sealed class FullProgress(Action<int> completed) : IProgress<SimProgress>
    {
        public void Report(SimProgress value) => completed(value.CompletedFights);
    }
}
