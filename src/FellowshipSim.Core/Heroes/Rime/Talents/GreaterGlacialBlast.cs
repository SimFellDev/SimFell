using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class GreaterGlacialBlast : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<GlacialBlast>() is { } glacialBlast)
        {
            glacialBlast.AddDamageMultiplier(Constants.DamageIncreaseAndCastTimeIncreaseAdditionalDamage);
            glacialBlast.ExtraCastTimeSeconds += Constants.DamageIncreaseAndCastTimeIncreaseCastTimeIncreaseDuration;
        }
        hero.GetAbility<TalonStrike>()?.AddDamageMultiplier(Constants.DamageIncreaseAndCastTimeIncreaseAdditionalDamage);
    }
}
