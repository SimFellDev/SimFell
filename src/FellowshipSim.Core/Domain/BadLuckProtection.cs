using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

public static class BadLuckProtection
{
    private const int BisectionSteps = 60;

    private static readonly ConcurrentDictionary<double, double> Steps = new();

    public static double StepFor(double averageChance) => Steps.GetOrAdd(averageChance, average =>
    {
        var low = 0.0;
        var high = 1.0;
        for (var i = 0; i < BisectionSteps; i++)
        {
            var mid = (low + high) / 2;
            if (AverageChance(mid) < average) low = mid;
            else high = mid;
        }
        return (low + high) / 2;
    });

    public static double AverageChance(double step)
    {
        var none = 1.0;
        var rollsPerProc = 0.0;
        for (var n = 1; none > 0.0; n++)
        {
            var chance = Math.Min(1.0, n * step);
            rollsPerProc += n * none * chance;
            none *= 1.0 - chance;
        }
        return 1.0 / rollsPerProc;
    }
}
