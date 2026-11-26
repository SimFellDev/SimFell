namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// One side of one fight or of several merged (<see cref="Add"/>): each creature by gameID, and the fights' seconds,
/// summed. A sim's side has each of its fights.
/// </summary>
public sealed class EnemySideTally
{
    public Dictionary<int, EnemyCreatureTally> Creatures { get; } = [];

    /// <summary>The fights' seconds, summed.</summary>
    public double Seconds { get; set; }

    public EnemyCreatureTally Creature(int id, string name)
    {
        if (!Creatures.TryGetValue(id, out var creature)) Creatures[id] = creature = new EnemyCreatureTally { Name = name };
        return creature;
    }

    public void Add(EnemySideTally other)
    {
        Seconds += other.Seconds;
        foreach (var (id, creature) in other.Creatures) Creature(id, creature.Name).Add(creature);
    }
}
