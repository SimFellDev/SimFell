namespace FellowshipSim.Core.Engine;

public enum CastRefusalKind
{
    None,
    Requirement,
    Cooldown,
    GlobalCooldown,
    Reacting,
    AlreadyCasting,
    Dead,
    NoTarget,
    NoPartyMember,
}
