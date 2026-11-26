namespace FellowshipSim.Core.Domain;

/// <summary>
/// The members of a party a cast of a creature ability hits: the ability's <c>TargetAcquisitionPolicy</c> and
/// <c>TargetSelectionPolicy</c> (game data <c>targetAcquisition</c> and <c>targetSelection</c>). An ability with no policy in
/// the asset has no rule (<see cref="CreatureAbilitySlot.Target"/> is null). A selection field unset in the asset has the
/// native constructor default of the policy class, the value of each property below (Fellowship_Data_Extractor WP01).
/// </summary>
public sealed record CreatureTargetRule
{
    public required CreatureTargetAcquisition Acquisition { get; init; }

    /// <summary>The selection policy; null for an acquisition with no selection policy.</summary>
    public CreatureTargetSelection? Selection { get; init; }

    /// <summary>The Blueprint class of a <see cref="CreatureTargetSelection.Blueprint"/> selection.</summary>
    public string? SelectionBlueprint { get; init; }

    /// <summary>The threat mode of a <see cref="CreatureTargetSelection.Threat"/> selection.</summary>
    public CreatureThreatMode ThreatMode { get; init; } = CreatureThreatMode.ThreatSorted;

    /// <summary>The order of a <see cref="CreatureTargetSelection.RemainingHealthActorSet"/> selection.</summary>
    public CreatureHealthOrder HealthOrder { get; init; } = CreatureHealthOrder.LeastHealthLeft;

    /// <summary>The role a <see cref="CreatureTargetSelection.RandomPreferRoleActorSet"/> selection prefers.</summary>
    public Role PreferredRole { get; init; } = Role.Tank;

    /// <summary>The asset tags a <see cref="CreatureTargetSelection.RandomPreferTagActorSet"/> selection prefers.</summary>
    public IReadOnlyList<string> PreferredTags { get; init; } = [];

    /// <summary>The asset tags a selection avoids.</summary>
    public IReadOnlyList<string> AvoidedTags { get; init; } = [];

    public int MinTargets { get; init; } = 1;

    public int MaxTargets { get; init; } = 1;
}
