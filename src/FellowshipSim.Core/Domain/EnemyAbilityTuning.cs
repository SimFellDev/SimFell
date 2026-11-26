namespace FellowshipSim.Core.Domain;

/// <summary>
/// The values of a creature ability that no game data has, by ability ID:
/// <list type="bullet">
/// <item><see cref="HitShare"/>: the chance of a cast hitting a member in its area (an ability of
/// <see cref="CreatureTargetAcquisition.SphereAoe"/>, or an <see cref="CreatureAbilitySlot.Area"/> ability with no target
/// rule); 1 where no value is set.</item>
/// <item><see cref="StopShare"/>: the share of the ability's interruptible casts the party's DPS heroes stop; 0 where no
/// value is set. <see cref="StopSeconds"/> is the time into the cast of such a stop.</item>
/// </list>
/// <see cref="Logged"/> has the values from the logs, each with its fights named; a fight's
/// <see cref="SimulationContext.EnemyTuning"/> reads them.
/// </summary>
public sealed class EnemyAbilityTuning(IReadOnlyDictionary<int, double>? hitShares = null,
    IReadOnlyDictionary<int, (double Share, double Seconds)>? stops = null)
{
    /// <summary>The values from the logs.</summary>
    public static EnemyAbilityTuning Logged { get; } = new();

    private readonly IReadOnlyDictionary<int, double> _hitShares = hitShares ?? new Dictionary<int, double>();
    private readonly IReadOnlyDictionary<int, (double Share, double Seconds)> _stops = stops ?? new Dictionary<int, (double, double)>();

    /// <summary>The chance of a cast of ability <paramref name="abilityId"/> hitting a member in its area; 1 where no value is set.</summary>
    public double HitShare(int abilityId) => _hitShares.GetValueOrDefault(abilityId, 1.0);

    /// <summary>The share of ability <paramref name="abilityId"/>'s interruptible casts the party's DPS heroes stop; 0 where no value is set.</summary>
    public double StopShare(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Share : 0.0;

    /// <summary>The seconds into a cast of ability <paramref name="abilityId"/> at which the party's DPS heroes stop it; 0 where no value is set.</summary>
    public double StopSeconds(int abilityId) => _stops.TryGetValue(abilityId, out var stop) ? stop.Seconds : 0.0;
}
