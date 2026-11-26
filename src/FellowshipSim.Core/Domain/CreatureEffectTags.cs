namespace FellowshipSim.Core.Domain;

/// <summary>The <c>EffectType</c> tags of an effect an ability applies that the enemy actions read.</summary>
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
