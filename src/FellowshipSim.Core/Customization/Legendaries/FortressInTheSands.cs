using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 579: "Your Solar Shield now also reduces all damage taken by 20%. Fortress in the Sands: When you take
/// damage that would kill you, Solar Shield is applied to you for free. Fortress in the Sands can occur once every 30
/// seconds." The engine has the reduction; the free shield is not modeled.
/// </summary>
public partial class FortressInTheSands : Legendary
{
    /// <summary>Effect 3367, Solar Shield's effect 2551's linked effect on its target under legendary power 579.</summary>
    public const int ReductionEffectId = 3367;

    /// <summary>
    /// Effect 3367's modifier: IncomingDamageMultiplier MultiplyCompound 0.8 (export record of effect 3367, <c>linkedBy</c>
    /// effect 2551 with legendary power 579, build 26320967). UNVERIFIED: no log check of the hits under it.
    /// </summary>
    public const double ReductionIncomingDamageMultiplier = 0.8;

    /// <summary>The reduction while Solar Shield is on Xavian: it comes with the shield and ends with it.</summary>
    public static readonly AuraDef Reduction = AuraDef.Effect("Fortress in the Sands", ReductionEffectId, SolarShield.Constants.BuffDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, ReductionIncomingDamageMultiplier));

    public override void Bind(Hero hero)
    {
        if (hero is not Xavian xavian) return;
        xavian.SolarShield.Shielded += (ctx, _) => hero.Auras.Apply(Reduction, ctx.CurrentTime);
        xavian.SolarShield.UsedUp += ctx => hero.Auras.Remove(Reduction, ctx.CurrentTime);
    }
}
