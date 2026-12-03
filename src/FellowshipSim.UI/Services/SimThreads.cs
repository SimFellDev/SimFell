namespace FellowshipSim.UI.Services;

public static class SimThreads
{
    public static int Available { get; set; } = Environment.ProcessorCount;

    public static int Default { get; set; } = HalfOf(Environment.ProcessorCount);

    public static int HalfOf(int cores) => Math.Max(1, cores / 2);
}
