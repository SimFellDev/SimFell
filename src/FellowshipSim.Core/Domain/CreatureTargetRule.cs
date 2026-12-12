namespace FellowshipSim.Core.Domain;

public sealed record CreatureTargetRule
{
    public required CreatureTargetAcquisition Acquisition { get; init; }

    public CreatureTargetSelection? Selection { get; init; }

    public string? SelectionBlueprint { get; init; }

    public CreatureThreatMode ThreatMode { get; init; } = CreatureThreatMode.ThreatSorted;

    public CreatureHealthOrder HealthOrder { get; init; } = CreatureHealthOrder.LeastHealthLeft;

    public Role PreferredRole { get; init; } = Role.Tank;

    public IReadOnlyList<CreatureTag> PreferredTags { get; init; } = [];

    public IReadOnlyList<CreatureTag> AvoidedTags { get; init; } = [];

    public int MinTargets { get; init; } = 1;

    public int MaxTargets { get; init; } = 1;
}
