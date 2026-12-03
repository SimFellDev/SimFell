using FellowshipSim.Core.Heroes.Vigour.Abilities;

namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class RadiantSoul : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        double power = Constants.InstantFrontalConeDamageHealTalentDotHotExtensionDoTHotCoefficientScaler;
        vigour.RuneOfRenewal.PowerMultipliers.Add(_ => power);
        vigour.Soulbrand.PowerMultipliers.Add(_ => power);
    }
}
