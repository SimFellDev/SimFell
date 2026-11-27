using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 395 (Vigour): "Your Spirit Refunds grant you Harmonizing Refractions for 18 seconds, causing your next cast
/// of Soulbrand, Rune of Renewal, Luminous Barrier, or Dawnbreaker Orb to have 50% increased power. You can have up to 3
/// stacks of Harmonizing Refractions." Effect 2294. A Rune of Renewal cast with it keeps its ×1.5 in its echoes' HealScale
/// (game-data-authority, build 26320967). UNVERIFIED: no Vigour of the logs has it.
/// </summary>
public partial class HarmonizingRefractions : Legendary
{
    public const int BuffEffectId = 2294;

    /// <summary>The 3 stacks of the power's text.</summary>
    public const int MaxStacks = 3;

    public static readonly AuraDef Buff = AuraDef.Effect("Harmonizing Refractions", BuffEffectId, Constants.TalentSpiritProcBuffNextRuneSpenderIncreasedPowerDuration, MaxStacks);

    public override void Bind(Hero hero)
    {
        if (hero is not Vigour vigour) return;
        vigour.OnSpiritRefund += (_, _, ctx) => vigour.Auras.Apply(Buff, ctx.CurrentTime);
        vigour.CastPowers.Add((ctx, ability) =>
        {
            if (ability is not (Soulbrand or RuneOfRenewal or LuminousBarrier or DawnbreakerOrb)) return 1.0;
            if (!vigour.Auras.HasAura(Buff, ctx.CurrentTime)) return 1.0;
            vigour.Auras.ConsumeStack(Buff, ctx.CurrentTime);
            return Constants.TalentSpiritProcBuffNextRuneSpenderIncreasedPowerMultiplier;
        });
    }
}
