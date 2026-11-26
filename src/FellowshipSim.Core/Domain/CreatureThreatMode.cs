namespace FellowshipSim.Core.Domain;

/// <summary>The threat mode of a <see cref="CreatureTargetSelection.Threat"/> rule (game data <c>targetSelection.threatMode</c>).</summary>
public enum CreatureThreatMode
{
    ThreatSorted,
    RandomPreferNonHighestThreat,
    ThreatSortedPreferNonHighestThreat,
}
