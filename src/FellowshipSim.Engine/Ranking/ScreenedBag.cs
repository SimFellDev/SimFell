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

    private sealed record SideFit(StatFit Fit, double Error, double PercentLeft);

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

    public IReadOnlyList<BagCandidate> Sample(int most, int mostOfACombination = int.MaxValue)
    {
        var shares = new IdentityTable<Share>(_reader, _ => new Share());
        var axes = Enumerable.Range(0, StatAxes.Count).Select(_ => new AxisRange()).ToList();
        foreach (var at in Places())
        {
            shares.Of(_candidates[at]).Left++;
            var values = _reader.AxesOf(_candidates[at]);
            for (var axis = 0; axis < axes.Count; axis++) axes[axis].Add(at, values[axis]);
        }

        var count = (int)Math.Min(Math.Min(most, BesidesWorn), (long)mostOfACombination * shares.Values.Count);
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
        var fit = FitOf(request, r => ValueOf(r.Mean, request.Measure), r => r.Margin);
        var sides = SidesOf(request);
        var error = Math.Max(fit.Error, request.LeastError);
        var identities = new IdentityTable<int>(_reader, fit.IdentityOf);
        var values = new float[_candidates.Count];
        var reaches = new LossReach[sides.Count > 0 ? _candidates.Count : 0];
        var best = float.NegativeInfinity;
        var bestOver = float.NegativeInfinity;
        foreach (var at in Places())
        {
            values[at] = (float)fit.Of(_reader.AxesOf(_candidates[at]), identities.Of(_candidates[at]));
            if (sides.Count > 0) reaches[at] = ReachOf(at);
            if (ReachAt(at) == LossReach.Over) bestOver = Math.Max(bestOver, values[at]);
            else best = Math.Max(best, values[at]);
        }
        var everyOneOver = float.IsNegativeInfinity(best);
        if (everyOneOver) best = bestOver;

        var least = best - StatScreen.ErrorsApart * error;
        var reaching = 0;
        var picked = new PriorityQueue<int, float>(request.MostPicks + 1);
        var over = new PriorityQueue<int, float>();
        var within = new PriorityQueue<int, float>();
        var mostWithin = sides.Count > 0 ? (request.MostPicks + 1) / 2 : 0;
        foreach (var at in Places())
        {
            if (values[at] < least) continue;
            var reach = ReachAt(at);
            if (everyOneOver || reach != LossReach.Over) reaching++;
            Add(reach == LossReach.Over ? over : picked, at, request.MostPicks);
            if (reach == LossReach.Within) Add(within, at, mostWithin);
        }
        var firstPlaces = InOrder(within).ToList();
        IEnumerable<int> places = [.. firstPlaces, .. InOrder(picked).Except(firstPlaces), .. InOrder(over)];
        return new ScreenPicks([.. places.Take(request.MostPicks).Select(PickAt)], reaching, error, sides.Count > 0 ? new SideValues(sides[0].Error, sides[1].Error) : null);

        LossReach ReachAt(int at) => sides.Count > 0 ? reaches[at] : LossReach.Within;

        LossReach ReachOf(int at)
        {
            var reach = LossReach.Within;
            foreach (var side in sides)
            {
                var past = -GainOf(side, at) - side.PercentLeft;
                if (past > side.Error) return LossReach.Over;
                if (past > 0) reach = LossReach.InDoubt;
            }
            return reach;
        }

        double GainOf(SideFit side, int at) => side.Fit.Of(_reader.AxesOf(_candidates[at]), identities.Of(_candidates[at]));

        void Add(PriorityQueue<int, float> queue, int at, int most)
        {
            if (queue.Count < most) queue.Enqueue(at, values[at]);
            else if (most > 0) queue.EnqueueDequeue(at, values[at]);
        }

        ScreenPick PickAt(int at) => new(_candidates[at], ValueOf(values[at], request.Measure), sides.Count > 0 ? new SideValues(GainOf(sides[0], at), GainOf(sides[1], at)) : null);
    }

    private static IEnumerable<int> InOrder(PriorityQueue<int, float> queue) => queue.UnorderedItems.OrderByDescending(p => p.Priority).ThenBy(p => p.Element).Select(p => p.Element);

    private IReadOnlyList<SideFit> SidesOf(PickRequest request)
    {
        if (request is not { LossLimit: { } limit, Focus: { } focus }) return [];
        return [.. LossLimit.SidesOf(focus).Select(side =>
        {
            var fit = FitOf(request, r => r.Gains!.Value.Of(side), r => r.Margins!.Value.Of(side));
            return new SideFit(fit, Math.Max(fit.Error, request.LeastSideErrors?.Of(side) ?? 0), limit.PercentLeftOf(side));
        })];
    }

    private StatFit FitOf(PickRequest request, Func<ScreenRow, double> value, Func<ScreenRow, double> margin) =>
        new([.. request.Rows.Select(r => new FitRow(_reader.AxesOf(r.Candidate), CandidateIdentity.Of(_reader.KeyOf(r.Candidate)), value(r), margin(r)))]);

    private static double ValueOf(double mean, RankMeasure measure) => RankFocus.LowerIsBetter(measure) ? -mean : mean;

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
