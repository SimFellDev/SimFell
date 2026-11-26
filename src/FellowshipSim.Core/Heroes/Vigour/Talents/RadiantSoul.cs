using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

/// <summary>
/// Talent 654: "Rune of Renewal's healing, Luminous Barrier's absorb, and Soulbrand's damage is increased by 25%." Talent
/// record <c>changes</c>: HealScale and DamageScale MultiplyCompound 1.25 on abilities 994, 995 and 999 and effects 1315,
/// 1319 and 2432 (tuning <c>DoTHotCoefficientScaler</c> 1.25).
/// </summary>
public partial class RadiantSoul : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        double power = Constants.InstantFrontalConeDamageHealTalentDotHotExtensionDoTHotCoefficientScaler;
        vigour.RuneOfRenewal.PowerMultipliers.Add(_ => power);
        vigour.LuminousBarrier.PowerMultipliers.Add(_ => power);
        vigour.Soulbrand.PowerMultipliers.Add(_ => power);
    }
}
