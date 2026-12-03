using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

public static class BadLuckProtection
{
    private static readonly ConcurrentDictionary<double, double> Steps = new();

    public static double StepFor(double averageChance) => Steps.GetOrAdd(averageChance, average =>
    {
        double low = 0.0, high = 1.0;
        for (int i = 0; i < 60; i++)
        {
            double mid = (low + high) / 2;
            if (AverageChance(mid) < average) low = mid;
            else high = mid;
        }
        return (low + high) / 2;
    });

    public static double AverageChance(double step)
    {
        double none = 1.0, rollsPerProc = 0.0;
        for (int n = 1; none > 0.0; n++)
        {
            double chance = Math.Min(1.0, n * step);
            rollsPerProc += n * none * chance;
            none *= 1.0 - chance;
        }
        return 1.0 / rollsPerProc;
    }
}
