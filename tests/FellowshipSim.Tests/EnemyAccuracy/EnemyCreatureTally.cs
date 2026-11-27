namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One side's values of one creature (by its gameID, 0 for the log's Environment): its instances' seconds in combat,
/// summed, and its abilities by ID.
/// </summary>
public sealed class EnemyCreatureTally
{
    public string Name { get; set; } = "";

    public double Seconds { get; set; }

    /// <summary>
    /// The sim's auto attack casts of an enemy with no crowd control immunity, and those cast under an AttackSpeed below 1 (an
    /// aura such as Al'zerac's Shackle's Slow): <see cref="EnemyHeroComparison"/> reads the tank hero's Slow from them.
    /// </summary>
    public long AutoCasts { get; set; }

    public long SlowedAutoCasts { get; set; }

    public Dictionary<int, EnemyAbilityTally> Abilities { get; } = [];

    public EnemyAbilityTally Ability(int id, string name)
    {
        if (!Abilities.TryGetValue(id, out var ability)) Abilities[id] = ability = new EnemyAbilityTally { Name = name };
        return ability;
    }

    public void Add(EnemyCreatureTally other)
    {
        if (Name.Length == 0) Name = other.Name;
        Seconds += other.Seconds;
        AutoCasts += other.AutoCasts;
        SlowedAutoCasts += other.SlowedAutoCasts;
        foreach (var (id, ability) in other.Abilities) Ability(id, ability.Name).Add(ability);
    }
}
