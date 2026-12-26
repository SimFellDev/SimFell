using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed class ScreenedBag
{
    private const int CandidatesBetweenStops = 1 << 16;

    private const int SampleSeed = 1;

    private sealed class Share
    {
        public int Left { get; set; }
        public int Wanted { get; set; }
    }

    private readonly BagRequest _request;
    private readonly CandidateReader _reader;
    private readonly IReadOnlyList<BagCandidate> _candidates;
    private readonly int _worn;
    private readonly CancellationToken _stop;

    public ScreenedBag(BagRequest request, CancellationToken ct = default)
    {
        _request = request;
        _stop = ct;
        _reader = new CandidateReader(request.Selection, request.ArmorCounts);
        _candidates = BagCombinations.Distinct(request.Selection, request.ArmorCounts, ct);
        var worn = _reader.Worn;
        var axes = StatAxes.Of(worn);
        _worn = -1;
        for (var at = 0; at < _candidates.Count && _worn < 0; at++)
        {
            StopAt(at);
            if (_reader.AxesOf(_candidates[at]) == axes && _reader.KeyOf(_candidates[at]) == worn) _worn = at;
        }
    }

    private int BesidesWorn => _candidates.Count - (_worn < 0 ? 0 : 1);

    public BagEnumeration Enumeration()
    {
        var changes = _reader.CapacityVaries && Places().Any(at => _reader.KeyOf(_candidates[at]).Capacity != _reader.Worn.Capacity);
        return new BagEnumeration(_candidates.Count, BesidesWorn, changes, BesidesWorn <= _request.CandidateLimit ? [.. Places().Select(at => _candidates[at])] : null);
    }

    public IReadOnlyList<BagCandidate> Sample(int most)
    {
        var count = Math.Min(most, BesidesWorn);
        var shares = new IdentityTable<Share>(_reader, _ => new Share());
        var axes = Enumerable.Range(0, StatAxes.Count).Select(_ => new AxisRange()).ToList();
        foreach (var at in Places())
        {
            shares.Of(_candidates[at]).Left++;
            var values = _reader.AxesOf(_candidates[at]);
            for (var axis = 0; axis < axes.Count; axis++) axes[axis].Add(at, values[axis]);
        }

        var sample = axes.Where(a => a.Varies).SelectMany(a => new[] { a.LowestAt, a.HighestAt }).Distinct().Take(count).ToHashSet();
        foreach (var at in sample) shares.Of(_candidates[at]).Left--;
        GiveEvenly(shares.Values, count - sample.Count);

        var random = new Random(SampleSeed);
        foreach (var at in Places())
        {
            if (sample.Contains(at)) continue;
            var share = shares.Of(_candidates[at]);
            if (random.Next(share.Left--) >= share.Wanted) continue;
            share.Wanted--;
            sample.Add(at);
        }
        return [.. sample.Order().Select(at => _candidates[at])];
    }

    public ScreenPicks Pick(PickRequest request)
    {
        var fit = new StatFit([.. request.Rows.Select(r => new FitRow(_reader.AxesOf(r.Candidate), CandidateIdentity.Of(_reader.KeyOf(r.Candidate)), ValueOf(r.Mean, request.Measure), r.Margin))]);
        var error = Math.Max(fit.Error, request.LeastError);
        var identities = new IdentityTable<int>(_reader, fit.IdentityOf);
        var values = new float[_candidates.Count];
        var best = float.NegativeInfinity;
        foreach (var at in Places())
        {
            values[at] = (float)fit.Of(_reader.AxesOf(_candidates[at]), identities.Of(_candidates[at]));
            best = Math.Max(best, values[at]);
        }

        var least = best - StatScreen.ErrorsApart * error;
        var reaching = 0;
        var picked = new PriorityQueue<int, float>(request.MostPicks + 1);
        foreach (var at in Places())
        {
            if (values[at] < least) continue;
            reaching++;
            if (picked.Count < request.MostPicks) picked.Enqueue(at, values[at]);
            else if (request.MostPicks > 0) picked.EnqueueDequeue(at, values[at]);
        }
        return new ScreenPicks(
            [.. picked.UnorderedItems.OrderByDescending(p => p.Priority).ThenBy(p => p.Element).Select(p => new ScreenPick(_candidates[p.Element], ValueOf(p.Priority, request.Measure)))],
            reaching, error);
    }

    private static double ValueOf(double mean, RankMeasure measure) => measure == RankMeasure.Ehrps ? -mean : mean;

    private static void GiveEvenly(IEnumerable<Share> shares, int count)
    {
        var open = shares.OrderBy(s => s.Left).ToList();
        for (var at = 0; at < open.Count; at++)
        {
            open[at].Wanted = Math.Min(open[at].Left, (count + open.Count - at - 1) / (open.Count - at));
            count -= open[at].Wanted;
        }
    }

    private IEnumerable<int> Places()
    {
        for (var at = 0; at < _candidates.Count; at++)
        {
            StopAt(at);
            if (at != _worn) yield return at;
        }
    }

    private void StopAt(int at)
    {
        if (at % CandidatesBetweenStops == 0) _stop.ThrowIfCancellationRequested();
    }
}
