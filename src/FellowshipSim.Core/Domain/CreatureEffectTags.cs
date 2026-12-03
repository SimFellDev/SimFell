namespace FellowshipSim.Core.Domain;

[Flags]
public enum CreatureEffectTags
{
    None = 0,
    Stun = 1 << 0,
    Dot = 1 << 1,
    Debuff = 1 << 2,
    CrowdControl = 1 << 3,
    Buff = 1 << 4,
}
