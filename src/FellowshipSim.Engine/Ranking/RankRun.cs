using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class RankRun
{
    public const int BatchChunks = 8;

    public const double WrongDropChance = 0.01;

    private const int TestsOfACandidateWithALimit = 3;

    private const int Over = 1;

    private const int Within = -1;

    private readonly Lock _lock = new();
    private readonly RankRequest _request;
    private readonly List<Entry> _entries;
    private readonly List<RankStageReport> _reports = [];
    private readonly Queue<Entry> _waiting = new();
    private readonly List<Entry> _withTheirFights = [];
    private FightScale? _scale;
    private double _percentBase;
    private List<Entry> _inStage = [];
    private TaskCompletionSource _added = NewSignal();
    private readonly HashSet<Entry> _finished = [];
    private long _chunksToGive;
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
        if (request.Options.LossLimit is { } limit && !(LossLimit.AppliesTo(request.Options.Focus) && LossLimit.IsInRange(limit.Percent)))
        {
            throw new SimEngineException($"The largest loss allowed is {LossLimit.RangeText}, for the {nameof(RankMeasure.Balance)} focus of a tank or a healer.");
        }
        _request = request;
        _entries = [new Entry(0, null), .. request.Candidates.Select((c, i) => new Entry(i + 1, c))];
        _expectedFullFights = request.Options.FullResults > 0 ? (1L + Math.Min(request.Options.FullResults, request.Candidates.Count)) * request.Settings.Iterations : 0;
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
                return StagesDone
                    ? new RankProgress(stages + 1, stages, _fullFights, _expectedFullFights)
                    : new RankProgress(Stage, stages, _fights, _expectedFights, _finished.Count(e => e != Worn), Candidates);
            }
        }
    }

    public static double ClearErrors(int candidates, int stages, double degreesOfFreedom) =>
        StudentT.ErrorsOf(Math.Sqrt(2 * Math.Log((double)Math.Max(1, candidates) * stages / (2 * WrongDropChance))), degreesOfFreedom);

    public IReadOnlyList<RankWork> Take(int runners)
    {
        lock (_lock)
        {
            var share = (int)Math.Clamp((_chunksToGive + runners - 1) / runners, 1, BatchChunks);
            var batch = new List<RankWork>();
            while (share > 0 && _waiting.TryPeek(out var entry))
            {
                var chunks = Math.Min(share, entry.WantedChunks - entry.NextChunk);
                batch.Add(new RankWork(entry.Index, entry.Candidate, Stage, entry.NextChunk, chunks));
                entry.NextChunk += chunks;
                share -= chunks;
                _chunksToGive -= chunks;
                if (entry.NextChunk == entry.WantedChunks) _waiting.Dequeue();
            }
            return batch;
        }
    }

    public void Add(IReadOnlyList<RankWorkResult> results)
    {
        lock (_lock)
        {
            foreach (var (index, firstChunk, chunks) in results)
            {
                var entry = _entries[index];
                for (var i = 0; i < chunks.Count; i++) entry.Fights.Add(firstChunk + i, chunks[i]);
                _fights += (long)chunks.Count * RankSims.ChunkFights;
                if (entry.HasItsFights) _withTheirFights.Add(entry);
            }
            FinishOrTopUp();
            _added.TrySetResult();
            _added = NewSignal();
        }
    }

    private Task? WaitForAdded()
    {
        lock (_lock) return HasTheStagesFights ? null : _added.Task;
    }

    private bool HasTheStagesFights => _finished.Count == _inStage.Count;

    private int Candidates => _inStage.Count - 1;

    private void FinishOrTopUp()
    {
        if (_scale == null && !_withTheirFights.Contains(Worn)) return;
        foreach (var entry in _withTheirFights) entry.Fights.Read();
        if (_scale == null) UseWornMeans();
        foreach (var entry in _withTheirFights)
        {
            var fights = CurrentStage.WithTopUp(DeviationPercentOf(entry), entry.Fights.Count, ShareOf(entry));
            if (fights > entry.Fights.Count) Want(entry, fights);
            else _finished.Add(entry);
        }
        _withTheirFights.Clear();
    }

    private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void EndStage()
    {
        lock (_lock)
        {
            if (StagesDone || !HasTheStagesFights) throw new InvalidOperationException($"Stage {Stage} has builds with fights to run.");
            KeepSurvivors();
        }
    }

    private void KeepSurvivors()
    {
        UseWornMeans();
        var candidates = _inStage.Where(e => e.Candidate != null).ToList();
        var reached = CurrentStage.SurvivorsReach == RankReach.Base ? Worn : Ranked(_inStage.Where(CanLead)).First();
        var kept = Ranked(candidates.Where(e => !IsClearlyBehind(e, reached) && !IsClearlyOverTheLimit(e))).ToList();
        var survivors = SurvivorsOf(kept, CurrentStage.MostSurvivors);
        _reports.Add(new RankStageReport(candidates.Count, survivors.Count, kept.Count > survivors.Count, _fights, CurrentStage.TargetError, CurrentStage.Precision));
        if (Stage < _request.Options.Stages.Count && survivors.Count > 0) Begin(Stage + 1, [Worn, .. survivors]);
        else StagesDone = true;
    }

    private bool IsClearlyBehind(Entry entry, Entry reached)
    {
        var difference = SampleDifference.Of(SampleOf(entry), SampleOf(reached));
        return IsClear(LowerFirst ? difference.Mean : -difference.Mean, difference);
    }

    private bool IsClear(double distance, SampleDifference difference) => distance > ClearErrors(Tests, _request.Options.Stages.Count, difference.DegreesOfFreedom) * difference.Error;

    private int Tests => _request.Candidates.Count * (Limit == null ? 1 : TestsOfACandidateWithALimit);

    private bool CanLead(Entry entry) => entry == Worn || Limit == null || LossLimit.SidesOf(Focus).All(side => IsClearlyPastTheLimit(entry, side, Within));

    private bool IsClearlyOverTheLimit(Entry entry) => Limit != null && LossLimit.SidesOf(Focus).Any(side => IsClearlyPastTheLimit(entry, side, Over));

    private bool IsClearlyPastTheLimit(Entry entry, RankMeasure side, int direction)
    {
        var scale = side == RankMeasure.Dps ? FightScale.OfDps : FightScale.OfSurvival;
        var worn = Worn.Fights.SampleOf(scale);
        if (worn.Mean <= 0) return direction == Within;
        var share = Limit!.FurthestShareOf(side);
        var difference = SampleDifference.Of(entry.Fights.SampleOf(scale), new FightSample(share * worn.Mean, share * share * worn.Variance, worn.Fights));
        return IsClear(direction * (RankFocus.LowerIsBetter(side) ? difference.Mean : -difference.Mean), difference);
    }

    private IReadOnlyList<Entry> SurvivorsOf(IReadOnlyList<Entry> kept, int most)
    {
        if (Limit is not { } limit || kept.Count <= most) return [.. kept.Take(most)];
        var worn = RowOf(Worn, null);
        var within = kept.Where(e => limit.HasMeasuredWithin(Focus, RowOf(e, null), worn)).Take((most + 1) / 2).ToHashSet();
        return [.. within, .. WithinFirst(kept.Where(e => !within.Contains(e))).Take(most - within.Count)];
    }

    private IEnumerable<Entry> WithinFirst(IEnumerable<Entry> entries)
    {
        if (Limit is not { } limit) return entries;
        var worn = RowOf(Worn, null);
        return entries.OrderBy(e => limit.OverOf(Focus, RowOf(e, null), worn) != null);
    }

    public async Task RunStagesAsync(int runners, Func<int, IReadOnlyList<RankWork>, CancellationToken, Task<IReadOnlyList<RankWorkResult>>> sims,
        IProgress<RankProgress>? progress, CancellationToken ct)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        while (!StagesDone)
        {
            ct.ThrowIfCancellationRequested();
            Report(progress);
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

    public async Task<RankResult> FinishAsync(Func<SimcProfile, SimSettings, IProgress<SimProgress>, Task<SimResult>> simulate, IProgress<RankProgress>? progress)
    {
        var rows = Rows();
        IReadOnlyList<Entry> full = _request.Options.FullResults > 0 ? [Worn, .. rows.Take(_request.Options.FullResults)] : [];
        _expectedFullFights = (long)full.Count * _request.Settings.Iterations;
        var results = new List<RankedResult>();
        foreach (var entry in full)
        {
            var before = _fullFights;
            var result = await simulate(RankSims.ProfileOf(_request.Base, entry.Candidate),
                _request.Settings.SeededFor(RunPart.FullResults, build: entry.Index), new FullProgress(completed => FullFights(before + completed, progress)));
            _expectedFullFights += result.Iterations - _request.Settings.Iterations;
            FullFights(before + result.Iterations, progress);
            results.Add(new RankedResult(entry.Candidate?.Id, result));
        }
        return new RankResult(RowOf(Worn, null), rows.Select(e => RowOf(e, rows[0])).ToList(), _reports, results,
            Focus.Survival == RankMeasure.Ehrps ? Worn.Fights.Dtps : null);
    }

    private RankStage CurrentStage => _request.Options.Stages[Stage - 1];

    private RankFocus Focus => _request.Options.Focus;

    private LossLimit? Limit => _request.Options.LossLimit;

    private bool LowerFirst => RankFocus.LowerIsBetter(Focus.Measure);

    private Entry Worn => _entries[0];

    private void Begin(int stage, List<Entry> entries)
    {
        Stage = stage;
        _inStage = entries;
        _fights = _expectedFights = 0;
        _finished.Clear();
        foreach (var entry in entries)
        {
            entry.LastStage = stage;
            Want(entry, BlockOf(entry));
            if (entry.HasItsFights) _withTheirFights.Add(entry);
        }
        FinishOrTopUp();
    }

    private int BlockOf(Entry entry) => entry.Fights.Count > 0
        ? CurrentStage.Block(DeviationPercentOf(entry), entry.Fights.Count, ShareOf(entry))
        : entry == Worn ? CurrentStage.WornBlock(Candidates) : CurrentStage.Block();

    private void UseWornMeans()
    {
        var (dps, survival) = (Worn.Fights.SampleOf(FightScale.OfDps).Mean, Worn.Fights.SampleOf(FightScale.OfSurvival).Mean);
        _scale = Focus switch
        {
            { Measure: RankMeasure.Dps } => FightScale.OfDps,
            { Measure: RankMeasure.Balance, Survival: RankMeasure.Ehrps } => FightScale.OfTanksBalance(dps, survival, Worn.Fights.Dtps),
            { Measure: RankMeasure.Balance } => FightScale.OfHealersBalance(dps, survival),
            _ => FightScale.OfSurvival,
        };
        _percentBase = Math.Max(Math.Abs(SampleOf(Worn).Mean), Focus.Measure == RankMeasure.Ehrps ? Worn.Fights.EhrpsFloor : 0);
    }

    private RankStage.Share ShareOf(Entry entry) => entry == Worn ? CurrentStage.OfWorn(Candidates) : CurrentStage.OfCandidate(Candidates);

    private double DeviationPercentOf(Entry entry)
    {
        var deviation = Math.Sqrt(SampleOf(entry).Variance);
        return deviation > 0 ? deviation / _percentBase * Percentage.PerFraction : 0;
    }

    private void Want(Entry entry, int fights)
    {
        var more = fights / RankSims.ChunkFights - entry.WantedChunks;
        if (more <= 0) return;
        if (entry.NextChunk == entry.WantedChunks) _waiting.Enqueue(entry);
        entry.WantedChunks += more;
        _chunksToGive += more;
        _expectedFights += (long)more * RankSims.ChunkFights;
    }

    private List<Entry> Rows() =>
        WithinFirst(_entries.Skip(1).GroupBy(e => e.LastStage).OrderByDescending(g => g.Key).SelectMany(Ranked)).ToList();

    private IEnumerable<Entry> Ranked(IEnumerable<Entry> entries) =>
        (LowerFirst ? entries.OrderBy(MeanOf) : entries.OrderByDescending(MeanOf)).ThenBy(e => e.Index);

    private FightSample SampleOf(Entry entry) => entry.Fights.SampleOf(_scale!.Value);

    private double MeanOf(Entry entry) => SampleOf(entry).Mean;

    private RankRow RowOf(Entry entry, Entry? best)
    {
        var ranked = MeanOf(entry, _scale!.Value);
        var hasBoth = Focus.Survival != null;
        return new RankRow(entry.Candidate?.Id, ranked.Mean, ranked.Margin, entry.Fights.Count, entry.LastStage, ranked.GainMargin,
            best == null || entry == best ? null : SampleDifference.Of(SampleOf(entry), SampleOf(best)).Margin,
            _request.Options.Stages[entry.LastStage - 1].Precision,
            hasBoth ? MeanOf(entry, FightScale.OfDps) : null, hasBoth ? MeanOf(entry, FightScale.OfSurvival) : null);
    }

    private MeasuredMean MeanOf(Entry entry, FightScale scale)
    {
        var sample = entry.Fights.SampleOf(scale);
        return new MeasuredMean(sample.Mean, DpsMoments.MarginOf(Math.Sqrt(sample.Variance), sample.Fights),
            entry == Worn ? null : SampleDifference.Of(sample, Worn.Fights.SampleOf(scale)).Margin);
    }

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
        public RankFights Fights { get; } = new();
        public int WantedChunks { get; set; }
        public int NextChunk { get; set; }
        public int LastStage { get; set; }

        public bool HasItsFights => Fights.Chunks == WantedChunks;
    }

    private sealed class FullProgress(Action<int> completed) : IProgress<SimProgress>
    {
        public void Report(SimProgress value) => completed(value.CompletedFights);
    }
}
