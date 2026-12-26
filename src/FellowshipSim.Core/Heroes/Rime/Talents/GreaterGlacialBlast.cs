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
            glacialBlast.AddDamageMultiplier(Tuned.DamageIncreaseAndCastTimeIncreaseAdditionalDamage);
            glacialBlast.ExtraCastTimeSeconds += Tuned.DamageIncreaseAndCastTimeIncreaseCastTimeIncreaseDuration;
        }
        hero.GetAbility<TalonStrike>()?.AddDamageMultiplier(Tuned.DamageIncreaseAndCastTimeIncreaseAdditionalDamage);
    }
}
