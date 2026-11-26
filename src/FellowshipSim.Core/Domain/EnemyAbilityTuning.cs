namespace FellowshipSim.Core.Domain;

/// <summary>
/// The values of a creature ability that no game data has, by ability ID:
/// <list type="bullet">
/// <item><see cref="HitShare"/>: the chance of a cast of an area ability (<see cref="CreatureAbilitySlot.Area"/> or
/// <see cref="CreatureTargetAcquisition.SphereAoe"/>) hitting each living member other than its picked ones; 1 where no
/// value is set. An area ability with a target rule hits no other member where no value is set.</item>
/// <item><see cref="PickedHitShare"/>: the chance of such a cast hitting each member it picked: its target rule's members,
/// or the enemy's threat target for an ability with no rule. Null where no value is set: the rule's members are hit, and
/// with no rule the threat target is one of the other members.</item>
/// <item><see cref="StopShare"/>: the share of the ability's interruptible casts the party's DPS heroes stop; 0 where no
/// value is set. <see cref="StopSeconds"/> is the time into the cast of such a stop.</item>
/// </list>
/// <see cref="Logged"/> has the values from the logs, each with its fights named; a fight's
/// <see cref="SimulationContext.EnemyTuning"/> reads them.
/// </summary>
public sealed class EnemyAbilityTuning(IReadOnlyDictionary<int, double>? hitShares = null,
    IReadOnlyDictionary<int, (double Share, double Seconds)>? stops = null, IReadOnlyDictionary<int, double>? pickedHitShares = null)
{
    // The values from the logs, by ability ID. Each dungeon's rows are a block under a comment naming it.
    private static readonly Dictionary<int, double> LoggedHitShares = new()
    {
    };

    private static readonly Dictionary<int, double> LoggedPickedHitShares = new()
    {
    };

    private static readonly Dictionary<int, (double Share, double Seconds)> LoggedStops = new()
    {
    };

    /// <summary>The values from the logs.</summary>
    public static EnemyAbilityTuning Logged { get; } = new(LoggedHitShares, LoggedStops, LoggedPickedHitShares);

    private readonly IReadOnlyDictionary<int, double> _hitShares = hitShares ?? new Dictionary<int, double>();
    private readonly IReadOnlyDictionary<int, (double Share, double Seconds)> _stops = stops ?? new Dictionary<int, (double, double)>();
    private readonly IReadOnlyDictionary<int, double> _pickedHitShares = pickedHitShares ?? new Dictionary<int, double>();

    /// <summary>The chance of a cast of ability <paramref name="abilityId"/> hitting each other member in its area; 1 where no value is set.</summary>
    public double HitShare(int abilityId) => _hitShares.GetValueOrDefault(abilityId, 1.0);

    /// <summary>True when ability <paramref name="abilityId"/> has a <see cref="HitShare"/> value set.</summary>
    public bool HasHitShare(int abilityId) => _hitShares.ContainsKey(abilityId);

    /// <summary>The chance of a cast of area ability <paramref name="abilityId"/> hitting each member it picked; null where no value is set.</summary>
    public double? PickedHitShare(int abilityId) => _pickedHitShares.TryGetValue(abilityId, out double share) ? share : null;

    /// <summary>The share of ability <paramref name="abilityId"/>'s interruptible casts the party's DPS heroes stop; 0 where no value is set.</summary>
    public double StopShare(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Share : 0.0;

    /// <summary>The seconds into a cast of ability <paramref name="abilityId"/> at which the party's DPS heroes stop it; 0 where no value is set.</summary>
    public double StopSeconds(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Seconds : 0.0;
}
