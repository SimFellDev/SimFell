using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The log IDs of the hero's gem and relic heals and absorbs a replay takes from the log, since their handlers stay off there
/// (<see cref="Hero.FollowsLog"/>): the heals of Reaper's Reprieve, Unyielding Vitality, Rogue's Resurgence and Gilded
/// Broach, and the absorbs of Sentinel's Bastion, each gem's at both ranks (the effects' IDs + 1,000,000).
/// </summary>
public static class FollowedGemEffects
{
    public static readonly IReadOnlySet<int> Heals = new HashSet<int>(new[]
    {
        Amethyst.ReapersReprieveEffectId, Amethyst.ReapersReprieveIIEffectId, Ruby.UnyieldingVitalityEffectId, Ruby.UnyieldingVitalityIIEffectId,
        Topaz.RoguesResurgenceEffectId, Topaz.RoguesResurgenceIIEffectId, GildedBroach.HealEffectId,
    }.Select(LogIds.Effect));

    public static readonly IReadOnlySet<int> Absorbs = new HashSet<int>(new[]
    {
        Emerald.SentinelsBastionEffectId, Emerald.SentinelsBastionIIEffectId,
    }.Select(LogIds.Effect));
}
