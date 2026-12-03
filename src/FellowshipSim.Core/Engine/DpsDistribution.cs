namespace FellowshipSim.Core.Engine;

public sealed record DpsDistribution(double Min, double Max, IReadOnlyList<int> Counts)
{
    public const int Bins = 50;

    public static DpsDistribution? Of(IReadOnlyList<double> fightDps)
    {
        if (fightDps.Count == 0) return null;
        double min = fightDps.Min(), max = fightDps.Max();
        int bins = max > min ? Bins : 1;
        var counts = new int[bins];
        foreach (double dps in fightDps) counts[Bin(dps, min, max, bins)]++;
        return new DpsDistribution(min, max, counts);
    }

    public int BinOf(double dps) => Bin(dps, Min, Max, Counts.Count);

    private static int Bin(double dps, double min, double max, int bins) =>
        max > min ? Math.Clamp((int)((dps - min) / (max - min) * bins), 0, bins - 1) : 0;
}
