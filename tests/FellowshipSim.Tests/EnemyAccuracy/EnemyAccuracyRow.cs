namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One creature's ability in the measure, the log beside the sim: each side's tally and its creature's seconds in combat,
/// each side's share of its party's unmitigated damage taken, the difficulty term of each fight with the tank's hero and the
/// fight's log hits of the row, and the targets it misses (<see cref="EnemyAccuracyReport"/>). <see cref="InSim"/> is true for a creature of the dungeon
/// text's groups.
/// </summary>
public sealed record EnemyAccuracyRow(int CreatureId, string Creature, int AbilityId, bool InSim, EnemyAbilityTally Log, EnemyAbilityTally Sim,
    double LogSeconds, double SimSeconds, double LogShare, double SimShare, IReadOnlyList<(int Level, string TankHero, double Term, int Hits)> DifficultyTerms)
{
    public string Name => Log.Name.Length > 0 ? Log.Name : Sim.Name;

    /// <summary>True when the ability is one of the creature's slots.</summary>
    public bool HasSlot => Log.HasSlot || Sim.HasSlot;

    /// <summary>The row's kind in the measure: <c>no creature</c> for a creature of no group of the sim, <c>no slot</c> for an ability of no slot, else empty.</summary>
    public string Kind => !InSim ? "no creature" : !HasSlot ? "no slot" : "";

    /// <summary>The names of the targets the row misses; none for a row under the share of a target or on every target.</summary>
    public IReadOnlyList<string> Misses { get; init; } = [];
}
