namespace FellowshipSim.Core.Domain;

/// <summary>
/// The outcome of an enemy's hit on a party member, as the combat log's <c>hitType</c> has it (FellowshipSim.Engine's
/// <c>RawHitType</c>: Miss 0, Hit 1, Critical 2, Block 4, Dodge 7, Parry 8).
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
