namespace FellowshipSim.Core.Engine;

public sealed class BrokenFightException(string problem) : Exception(problem)
{
    public const string NoEnd = "The fight has no end";

    public const string TooLong = "The fight takes too long";

    public const string NoDps = "The fight has no finite DPS";

    public const string NoResult = "The fight has no finite result";
}
