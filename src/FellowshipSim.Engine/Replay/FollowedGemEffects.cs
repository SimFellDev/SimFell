using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The log IDs of the hero's gem heals and absorbs a replay takes from the log, since their gems' handlers stay off there
/// (<see cref="Hero.FollowsLog"/>): the heals of Reaper's Reprieve, Unyielding Vitality and Rogue's Resurgence, and the
/// absorbs of Sentinel's Bastion, each at both ranks (their effects' IDs + 1,000,000).
/// </summary>
public static class FollowedGemEffects
{
    public static readonly IReadOnlySet<int> Heals = new HashSet<int>(new[]
    {
        Amethyst.ReapersReprieveEffectId, Amethyst.ReapersReprieveIIEffectId, Ruby.UnyieldingVitalityEffectId, Ruby.UnyieldingVitalityIIEffectId,
        Topaz.RoguesResurgenceEffectId, Topaz.RoguesResurgenceIIEffectId,
    }.Select(LogIds.Effect));

    public static readonly IReadOnlySet<int> Absorbs = new HashSet<int>(new[]
    {
        Emerald.SentinelsBastionEffectId, Emerald.SentinelsBastionIIEffectId,
    }.Select(LogIds.Effect));
}
