namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One side's values of one creature (by its gameID, 0 for the log's Environment): its instances' seconds in combat,
/// summed, and its abilities by ID.
/// </summary>
public sealed class EnemyCreatureTally
{
    public string Name { get; set; } = "";

    public double Seconds { get; set; }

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
        foreach (var (id, ability) in other.Abilities) Ability(id, ability.Name).Add(ability);
    }
}
