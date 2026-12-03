using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class RumblingStone : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<EarthFist>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<RisingEarth>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<StoneStomp>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<EarthfistBarrage>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<ShatterEarth>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<StoneShield>()?.AddDamageMultiplier(Constants.EarthTalentIncreasedDamageDamageMultiplier);
    }
}
