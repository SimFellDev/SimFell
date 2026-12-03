using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Engine.Replay;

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
