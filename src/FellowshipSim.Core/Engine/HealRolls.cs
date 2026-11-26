namespace FellowshipSim.Core.Engine;

/// <summary>
/// The rolls of a hero's heal, on a fight's <see cref="SimulationContext.PartyRng"/>: the <see cref="IOutcomeSource.ResolveHeal"/>
/// of <see cref="RandomOutcomeSource"/> and of a replay's sources. A heal rolls nothing on <see cref="SimulationContext.Rng"/>,
/// so the hero's damage rolls are the same with and without its heals.
/// </summary>
public static class HealRolls
{
    /// <summary>
    /// The crit (a roll under the crit chance, at most 1, for a heal that can crit) and then the spread
    /// (<see cref="IncomingRolls.Spread"/>). A heal with no crit chance and no spread rolls nothing.
    /// </summary>
    public static HealOutcome Resolve(SimulationRng rng, in HealRequest heal)
    {
        bool crit = heal.CanCrit && heal.CritChance > 0 && rng.Roll(Math.Min(heal.CritChance, 1.0));
        return new HealOutcome(crit, IncomingRolls.Spread(rng, heal.Spread));
    }
}
