namespace FellowshipSim.Core.Domain;

/// <summary>
/// One ability slot of a creature: an entry of the creature record's <c>abilities[]</c> that names an ability (the entries
/// naming an effect are not slots). It has the slot's own values (<c>AIBC_*</c> asset: phase, priority, activation, timers),
/// those of the ability's record (cast, range, target policy) and the ability's hits and applied effects.
/// </summary>
public sealed record CreatureAbilitySlot
{
    public required int AbilityId { get; init; }

    /// <summary>Null for an ability the export has no record of.</summary>
    public string? AbilityName { get; init; }

    /// <summary>The phase's tag, <c>AIPhase.DefaultCombat</c> for the phase named Default Combat; null where the creature's <c>phases</c> has no tag for the slot's phase.</summary>
    public string? PhaseTag { get; init; }

    /// <summary>The phase's name in the game data.</summary>
    public required string PhaseName { get; init; }

    /// <summary>Among the ready slots of an enemy, the highest priority casts.</summary>
    public int Priority { get; init; }

    public CreatureActivation Activation { get; init; }

    /// <summary>The difficulty (the game's difficulty number) from which the slot is in use; 0 for every difficulty. Game data: <c>difficultyUnlocked</c>, written above 0 only.</summary>
    public int DifficultyUnlocked { get; init; }

    /// <summary>Asset property <c>IsAbilityInterruptable</c> of the slot. <see cref="CastInterruptible"/> and <see cref="ChannelInterruptible"/> are the ability's own flags.</summary>
    public bool Interruptible { get; init; }

    /// <summary>
    /// Game data: <c>enabledByDefault</c>. The export has the field on 54 slots, all false, so a slot with no field is enabled
    /// (UNVERIFIED against the asset's default).
    /// </summary>
    public bool EnabledByDefault { get; init; } = true;

    public string? ActivationTag { get; init; }

    public bool PreserveCooldownBetweenPhases { get; init; }

    public SlotTimer InitialCooldown { get; init; }

    public SlotTimer Cooldown { get; init; }

    public SlotTimer InterruptCooldown { get; init; }

    public SlotTimer CcCooldown { get; init; }

    /// <summary>The slot's <c>PostAbilityPadding</c>: no slot of the enemy casts for it after this slot's cast.</summary>
    public SlotTimer Padding { get; init; }

    /// <summary>Seconds of the cast; 0 for an instant ability.</summary>
    public double CastTime { get; init; }

    /// <summary>Seconds of the channel; 0 for none.</summary>
    public double ChannelTime { get; init; }

    /// <summary>Seconds between a channel's ticks; 0 for none.</summary>
    public double ChannelTick { get; init; }

    public double? Range { get; init; }

    public double? Radius { get; init; }

    public int? MaxTargets { get; init; }

    public bool? CastInterruptible { get; init; }

    public bool? ChannelInterruptible { get; init; }

    /// <summary>Game data tag <c>AbilityType.AutoAttack</c>.</summary>
    public bool AutoAttack { get; init; }

    /// <summary>Game data tag <c>AbilityType.Aoe</c>.</summary>
    public bool Area { get; init; }

    /// <summary>The ability spawns a projectile actor.</summary>
    public bool Projectile { get; init; }

    public bool ChangeTargetOnTaunt { get; init; }

    /// <summary>Null for an ability with no target policy in the asset.</summary>
    public CreatureTargetRule? Target { get; init; }

    public IReadOnlyList<CreatureAbilityHit> Hits { get; init; } = [];

    public IReadOnlyList<CreatureAbilityEffect> Applies { get; init; } = [];

    /// <summary>
    /// The abilities the ability's record names in <c>additionalAbilities</c> and <c>grants</c>, and the abilities whose record
    /// has it as <c>triggeredBy</c> or <c>subcastOf</c>: a cast of the slot logs their IDs too (Searing Fissure, ability 2176,
    /// hits as 2312).
    /// </summary>
    public IReadOnlyList<int> SubAbilities { get; init; } = [];
}
