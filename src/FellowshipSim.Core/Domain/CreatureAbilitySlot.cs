namespace FellowshipSim.Core.Domain;

public sealed record CreatureAbilitySlot
{
    public required int AbilityId { get; init; }

    public string? AbilityName { get; init; }

    public string? PhaseTag { get; init; }

    public required string PhaseName { get; init; }

    public int Priority { get; init; }

    public CreatureActivation Activation { get; init; }

    public int DifficultyUnlocked { get; init; }

    public string? RequiredPinnacleTier { get; init; }

    public bool Interruptible { get; init; }

    public bool EnabledByDefault { get; init; } = true;

    public string? ActivationTag { get; init; }

    public bool PreserveCooldownBetweenPhases { get; init; }

    public SlotTimer InitialCooldown { get; init; }

    public SlotTimer Cooldown { get; init; }

    public SlotTimer InterruptCooldown { get; init; }

    public SlotTimer CcCooldown { get; init; }

    public SlotTimer Padding { get; init; }

    public double CastTime { get; init; }

    public double ChannelTime { get; init; }

    public double ChannelTick { get; init; }

    public double? Range { get; init; }

    public double? Radius { get; init; }

    public int? MaxTargets { get; init; }

    public bool? CastInterruptible { get; init; }

    public bool? ChannelInterruptible { get; init; }

    public bool AutoAttack { get; init; }

    public bool Area { get; init; }

    public bool Projectile { get; init; }

    public bool ChangeTargetOnTaunt { get; init; }

    public CreatureTargetRule? Target { get; init; }

    public IReadOnlyList<CreatureAbilityHit> Hits { get; init; } = [];

    public IReadOnlyList<CreatureAbilityEffect> Applies { get; init; } = [];

    public IReadOnlyList<int> SubAbilities { get; init; } = [];
}
