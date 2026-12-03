global using static FellowshipSim.Tests.Functional.TickMath;

namespace FellowshipSim.Tests.Functional;

public static class TickMath
{
    public static int FullTicks(double duration, double tick) => (int)Math.Floor(duration / tick + 1e-9);

    public static int PartialTick(double duration, double tick, double threshold = 0)
    {
        double left = duration - FullTicks(duration, tick) * tick;
        return threshold > 0 ? (left >= threshold - 1e-9 ? 1 : 0) : (left > 1e-9 ? 1 : 0);
    }
}
