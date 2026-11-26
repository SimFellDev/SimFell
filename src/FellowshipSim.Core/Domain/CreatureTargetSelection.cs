namespace FellowshipSim.Core.Domain;

/// <summary>The class of an ability's <c>TargetSelectionPolicy</c>: how a cast picks among the acquired actors (game data <c>targetSelection.type</c>).</summary>
public enum CreatureTargetSelection
{
    Threat,
    RandomActorSet,
    FurthestActorSet,
    ClosestActorSet,
    ActorSet,
    RemainingHealthActorSet,
    RandomPreferRoleActorSet,
    RandomPreferTagActorSet,
    RandomSequence,
    /// <summary>A Blueprint class of the game's own: <see cref="CreatureTargetRule.SelectionBlueprint"/> names it.</summary>
    Blueprint,
}
