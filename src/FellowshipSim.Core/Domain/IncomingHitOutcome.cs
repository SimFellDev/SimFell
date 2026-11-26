namespace FellowshipSim.Core.Domain;

/// <summary>
/// The outcome of an enemy's hit on a party member. The combat log's <c>hitType</c> has its own codes for the same
/// outcomes (FellowshipSim.Engine's <c>RawHitType</c>); the values of this enum are none of them.
/// </summary>
public enum IncomingHitOutcome
{
    Hit,
    Crit,
    Miss,
    Dodge,
    Parry,
    Block,
}
