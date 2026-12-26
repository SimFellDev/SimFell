namespace FellowshipSim.Engine.Ranking;

public sealed record LossLimit(double Percent, double DpsShare = 1, double SurvivalShare = 1)
{
    public const double End = Percentage.PerFraction;

    public const string RangeText = "a percent from 0 up to below 100";

    public static LossLimit? Of(double? percent) => percent is { } value ? new LossLimit(value) : null;

    public static bool IsInRange(double percent) => percent is >= 0 and < End;

    public static bool AppliesTo(RankFocus focus) => focus is { Measure: RankMeasure.Balance, Survival: not null };

    public static IReadOnlyList<RankMeasure> SidesOf(RankFocus focus) => focus.Survival is { } survival ? [RankMeasure.Dps, survival] : [];

    public double PercentLeftOf(RankMeasure side) =>
        RankFocus.LowerIsBetter(side) ? (End + Percent) / ShareOf(side) - End : End - (End - Percent) / ShareOf(side);

    public double FurthestShareOf(RankMeasure side) =>
        (RankFocus.LowerIsBetter(side) ? End + PercentLeftOf(side) : End - PercentLeftOf(side)) / End;

    public bool IsOver(RankGain gain) => -gain.Percent - gain.MarginPercent > PercentLeftOf(gain.Measure);

    public RankGain? OverOf(RankFocus focus, RankRow row, RankRow worn) =>
        GainsOf(focus, row, worn).Where(IsOver).OrderBy(g => g.Percent + PercentLeftOf(g.Measure)).Select(g => (RankGain?)g).FirstOrDefault();

    public bool HasMeasuredWithin(RankFocus focus, RankRow row, RankRow worn) => GainsOf(focus, row, worn).All(g => -g.Percent <= PercentLeftOf(g.Measure));

    public LossLimit After(RankRow before, RankRow after) =>
        this with { DpsShare = DpsShare * ShareKept(before.Dps, after.Dps), SurvivalShare = SurvivalShare * ShareKept(before.Survival, after.Survival) };

    private static IEnumerable<RankGain> GainsOf(RankFocus focus, RankRow row, RankRow worn) => SidesOf(focus).Select(side => RankGain.OfSide(side, row, worn)).OfType<RankGain>();

    private static double ShareKept(MeasuredMean? before, MeasuredMean? after) => before is { Mean: > 0 } && after is { Mean: > 0 } ? after.Mean / before.Mean : 1;

    private double ShareOf(RankMeasure side) => side == RankMeasure.Dps ? DpsShare : SurvivalShare;
}
