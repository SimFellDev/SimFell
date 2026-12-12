namespace FellowshipSim.Core.Dungeons;

public sealed record EnemyGroup(
    int Count,
    string Name,
    double? SpiritPoints = null,
    bool Priority = false,
    double? HitPoints = null,
    bool Boss = false,
    EnemyCast? Cast = null,
    string? Comment = null,
    double FirstSeenSeconds = 0,
    double? DiesSeconds = null,
    int? CreatureId = null)
{
    public string Name { get; init { field = value; TallyName = TallyName.Of(value); } } = Name;

    internal TallyName TallyName { get; private init; } = TallyName.Of(Name);

    public double? Health => HitPoints ?? Creature?.BaseHealth;

    public double Spirit => SpiritPoints ?? Creature?.SpiritPoints ?? 0;

    [System.Text.Json.Serialization.JsonIgnore]
    public CodexCreature? Creature => CreatureId is { } id ? GameCreatures.ById(id) : GameCreatures.ByName(Name);

    public string? Problem() => this switch
    {
        _ when string.IsNullOrWhiteSpace(Name) => "the enemy has a name",
        { Boss: true, Count: not 1 } => "a boss line is one boss",
        { Count: < 1 } => "the count is at least 1",
        { SpiritPoints: { } spirit } when !(spirit >= 0) => "the Spirit Points are 0 or more",
        { HitPoints: { } hp } when !(hp > 0) => "the hit points are more than 0",
        { CreatureId: { } creature } when GameCreatures.ById(creature) == null => $"creature {creature} is no creature of the game data",
        { Health: null } => "the enemy has hit_points, or the name of one creature of the game data",
        _ when !(FirstSeenSeconds >= 0) => "first_seen is 0 seconds or more",
        { DiesSeconds: { } dies } when !(dies > FirstSeenSeconds) => "dies is more than first_seen",
        { Cast: { } cast } when cast.Problem() is { } problem => problem,
        _ => null,
    };
}
