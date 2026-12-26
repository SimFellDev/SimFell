namespace FellowshipSim.Core.Domain;

public static class BadLuckProtection
{
    public const double SmallestSearchedAverage = 0.001;

    private const int BisectionSteps = 60;

    private const double NegligibleChance = 1e-30;

    public static double StepFor(double averageChance)
    {
        if (averageChance <= 0) return 0.0;
        if (averageChance >= 1) return 1.0;
        if (averageChance < SmallestSearchedAverage) return Math.PI / 2 * averageChance * averageChance;
        var low = 0.0;
        var high = 1.0;
        for (var i = 0; i < BisectionSteps; i++)
        {
            var mid = (low + high) / 2;
            if (AverageChance(mid) < averageChance) low = mid;
            else high = mid;
        }
        return (low + high) / 2;
    }

    public static double AverageChance(double step)
    {
        var none = 1.0;
        var rollsPerProc = 0.0;
        for (var n = 1; none > NegligibleChance; n++)
        {
            var chance = Math.Min(1.0, n * step);
            rollsPerProc += n * none * chance;
            none *= 1.0 - chance;
        }
        return 1.0 / rollsPerProc;
    }
}
