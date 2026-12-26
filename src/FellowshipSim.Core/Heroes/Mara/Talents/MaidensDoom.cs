using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class MaidensDoom : Talent
{
    public const double HealthThreshold = 0.30;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var maiden = hero.GetAbility<MaidenOfDeath>();
        if (maiden != null) maiden.DamageAgainst = enemy => enemy.HealthFraction <= Tuned.HealthThreshold ? Tuned.ChargedResourceRefillSelfBuffTalentIncreasedDamageDamageMultiplierAtLowHealth : maiden.Tuned.BuffDamage;
    }
}
