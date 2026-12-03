namespace FellowshipSim.Core.Engine;

public static class HealRolls
{
    public static HealOutcome Resolve(SimulationRng rng, in HealRequest heal)
    {
        bool crit = heal.CanCrit && heal.CritChance > 0 && rng.Roll(Math.Min(heal.CritChance, 1.0));
        return new HealOutcome(crit, IncomingRolls.Spread(rng, heal.Spread));
    }
}
