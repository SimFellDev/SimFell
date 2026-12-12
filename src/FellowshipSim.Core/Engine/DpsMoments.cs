namespace FellowshipSim.Core.Engine;

public readonly record struct DpsMoments(long Count, double Mean, double M2)
{
    public const double Z95 = 1.96;

    public const int TargetErrorMinimumFights = 100;

    public double StandardDeviation => Count > 0 ? Math.Sqrt(M2 / Count) : 0;

    public double Margin => MarginOf(StandardDeviation, Count);

    public double MarginPercent => MarginPercentOf(StandardDeviation, Count, Mean);

    public static double MarginOf(double standardDeviation, long count) => count > 0 ? Z95 * standardDeviation / Math.Sqrt(count) : 0;

    public static double MarginPercentOf(double standardDeviation, long count, double mean) =>
        mean > 0 && count > 0 ? MarginOf(standardDeviation, count) / mean * Percentage.PerFraction : double.PositiveInfinity;

    public bool Reached(double targetError) => targetError > 0 && Count >= TargetErrorMinimumFights && MarginPercent < targetError;

    public DpsMoments Merge(DpsMoments other)
    {
        if (other.Count == 0) return this;
        var count = Count + other.Count;
        var delta = other.Mean - Mean;
        return new DpsMoments(count, Mean + delta * other.Count / count, M2 + other.M2 + delta * delta * ((double)Count * other.Count / count));
    }
}
