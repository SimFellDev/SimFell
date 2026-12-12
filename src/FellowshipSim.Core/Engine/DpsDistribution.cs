namespace FellowshipSim.Core.Engine;

public sealed record DpsDistribution(double Min, double Max, IReadOnlyList<int> Counts, double? LowerQuartile = null, double? Median = null, double? UpperQuartile = null)
{
    public const int Bins = 50;

    public const double LowerQuartileFraction = 0.25;

    public const double MedianFraction = 0.5;

    public const double UpperQuartileFraction = 0.75;

    public static DpsDistribution? Of(IReadOnlyList<double> fightDps)
    {
        if (fightDps.Count == 0) return null;
        double[] sorted = [.. fightDps.Order()];
        var min = sorted[0];
        var max = sorted[^1];
        var bins = max > min ? Bins : 1;
        var counts = new int[bins];
        foreach (var dps in sorted) counts[Bin(dps, min, max, bins)]++;
        return new DpsDistribution(min, max, counts, Quantile(sorted, LowerQuartileFraction), Quantile(sorted, MedianFraction), Quantile(sorted, UpperQuartileFraction));
    }

    public int BinOf(double dps) => Bin(dps, Min, Max, Counts.Count);

    private static int Bin(double dps, double min, double max, int bins) =>
        max > min ? Math.Clamp((int)((dps - min) / (max - min) * bins), 0, bins - 1) : 0;

    private static double Quantile(double[] sorted, double share)
    {
        var at = (sorted.Length - 1) * share;
        var below = (int)at;
        return below + 1 < sorted.Length ? sorted[below] + (sorted[below + 1] - sorted[below]) * (at - below) : sorted[below];
    }
}
