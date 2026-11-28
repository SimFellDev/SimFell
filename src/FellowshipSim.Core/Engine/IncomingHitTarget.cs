namespace FellowshipSim.Core.Engine;

/// <summary>The members a cast of an <see cref="IncomingHitKind"/> hits (<see cref="DamagePatternRun"/>).</summary>
public enum IncomingHitTarget
{
    /// <summary>The hero when the hero has role <see cref="Domain.Role.Tank"/>, else the first living member with that role.</summary>
    Tank,

    /// <summary>Every living member that takes damage (<see cref="PartyMember.TakesDamage"/>).</summary>
    All,

    /// <summary><see cref="IncomingHitKind.Count"/> random living members.</summary>
    Random,

    /// <summary><see cref="IncomingHitKind.Count"/> random living members with a role other than <see cref="Domain.Role.Tank"/>.</summary>
    NotTank,
}
