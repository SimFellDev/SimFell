namespace FellowshipSim.Core.Domain;

/// <summary>What an ability targets (<see cref="Ability.TargetKind"/>).</summary>
public enum AbilityTargetKind
{
    /// <summary>An enemy: the cast's <see cref="EnemyTarget"/>.</summary>
    Enemy,

    /// <summary>The hero itself.</summary>
    Hero,

    /// <summary>One living party member: the cast's <see cref="PartyMember"/>, the hero's member when the cast names none.</summary>
    LivingMember,

    /// <summary>One dead party member: the cast's <see cref="PartyMember"/>, the hero's member when the cast names none.</summary>
    DeadMember,

    /// <summary>The party.</summary>
    Party,
}
