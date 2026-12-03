using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class FortressInTheSands : Legendary
{
    public const int ReductionEffectId = 3367;

    public const double ReductionIncomingDamageMultiplier = 0.8;

    public static readonly AuraDef Reduction = AuraDef.Effect("Fortress in the Sands", ReductionEffectId, SolarShield.Constants.BuffDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, ReductionIncomingDamageMultiplier));

    public override void Bind(Hero hero)
    {
        if (hero is not Xavian xavian) return;
        xavian.SolarShield.Shielded += (ctx, _) => hero.Auras.Apply(Reduction, ctx.CurrentTime);
        xavian.SolarShield.UsedUp += ctx => hero.Auras.Remove(Reduction, ctx.CurrentTime);
    }
}
