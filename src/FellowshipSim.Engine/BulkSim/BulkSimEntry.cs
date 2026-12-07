using FellowshipSim.Core;

namespace FellowshipSim.Engine.BulkSim;

public sealed record BulkSimEntry(string Profile)
{
    public SimProfile Sim()
    {
        SimProfile sim;
        try
        {
            sim = SimProfile.Parse(Profile);
        }
        catch (FormatException e)
        {
            throw new SimEngineException(e.Message, e);
        }
        if (HeroOf(sim) == null)
            throw new SimEngineException($"{sim.Profile.Build.Hero} is no hero of the engine ({string.Join(", ", Catalog.Heroes.Keys.Order(StringComparer.Ordinal))}).");
        return sim;
    }

    public static string? HeroOf(SimProfile sim) =>
        Catalog.Heroes.Keys.FirstOrDefault(h => h.Equals(sim.Profile.Build.Hero, StringComparison.OrdinalIgnoreCase));
}
