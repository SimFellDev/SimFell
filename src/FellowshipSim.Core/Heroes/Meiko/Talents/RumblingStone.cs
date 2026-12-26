using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class RumblingStone : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<EarthFist>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<RisingEarth>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<StoneStomp>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<EarthfistBarrage>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<ShatterEarth>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
        hero.GetAbility<StoneShield>()?.AddDamageMultiplier(Tuned.EarthTalentIncreasedDamageDamageMultiplier);
    }
}
