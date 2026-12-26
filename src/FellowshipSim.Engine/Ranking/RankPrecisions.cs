namespace FellowshipSim.Engine.Ranking;

public static class RankPrecisions
{
    public const int LeastFights = RankSims.ChunkFights;

    public const int MostFights = 2_000_000;

    private readonly record struct Percents(double Low, double Medium, double High);

    private static readonly Percents Dps = new(Low: 5, Medium: 0.2, High: 0.05);

    private static readonly Percents Ehrps = new(Low: 5, Medium: 0.7, High: 0.4);

    private static readonly Percents Hps = new(Low: 5, Medium: 0.5, High: 0.25);

    public static IReadOnlyList<RankPrecision> All { get; } = Enum.GetValues<RankPrecision>();

    public static double PercentOf(RankMeasure measure, RankPrecision precision)
    {
        var percents = measure switch
        {
            RankMeasure.Ehrps => Ehrps,
            RankMeasure.Hps => Hps,
            RankMeasure.Dps => Dps,
            _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, null),
        };
        return precision switch
        {
            RankPrecision.Low => percents.Low,
            RankPrecision.Medium => percents.Medium,
            _ => percents.High,
        };
    }

    public static int NumberOf(RankPrecision precision) => (int)precision;

    public static string NameOf(RankPrecision precision) => $"{precision} precision";

    public static string StageTextOf(RankPrecision precision) => $"Stage {NumberOf(precision)}, {NameOf(precision)}";
}
