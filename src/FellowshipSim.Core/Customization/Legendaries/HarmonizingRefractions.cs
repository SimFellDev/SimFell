using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class HarmonizingRefractions : Legendary
{
    public const int BuffEffectId = 2294;

    public const int MaxStacks = 3;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Harmonizing Refractions", BuffEffectId,
        t.Of<Tuning>().TalentSpiritProcBuffNextRuneSpenderIncreasedPowerDuration, t.Of<Tuning>().MaxStacks));

    public override void Bind(Hero hero)
    {
        if (hero is not Vigour vigour) return;
        vigour.OnSpiritRefund += (_, _, ctx) =>
        {
            if (Tuned.MaxStacks > 0) vigour.Auras.Apply(Buff, ctx.CurrentTime);
        };
        vigour.CastPowers.Add((ctx, ability) =>
        {
            if (ability is not (Soulbrand or RuneOfRenewal or LuminousBarrier or DawnbreakerOrb)) return 1.0;
            if (!vigour.Auras.HasAura(Buff, ctx.CurrentTime)) return 1.0;
            vigour.Auras.ConsumeStack(Buff, ctx.CurrentTime);
            return Tuned.TalentSpiritProcBuffNextRuneSpenderIncreasedPowerMultiplier;
        });
    }
}
