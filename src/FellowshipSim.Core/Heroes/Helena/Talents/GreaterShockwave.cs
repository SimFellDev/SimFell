using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class GreaterShockwave : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena || hero.GetAbility<Shockwave>() is not { } shockwave) return;
        shockwave.BonusToughnessShare += Constants.IncreasedToughnessAndDamageAdditionalToughnessBasedOnMax;
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability is Shockwave) cast.DamageMultiplier *= 1.0 + Constants.IncreasedToughnessAndDamageDamageMultiplierDamageMultiplierAtFullToughness * helena.ToughnessShare;
        };
    }
}
