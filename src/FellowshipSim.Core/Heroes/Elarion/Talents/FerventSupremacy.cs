using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class FerventSupremacy : Talent
{
    public const double BuffSeconds = 15.0;

    public static readonly AuraDef Buff = SkystridersSupremacy.Buff.WithDuration(BuffSeconds);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<SkystridersSupremacy>() is not { } supremacy) return;
        supremacy.AddCooldownPostAdditive(-Constants.ChargesCooldownAndDurationCooldownReductionInSeconds);
        supremacy.CastBuff = Buff;
        supremacy.ChargesGranted = Constants.SelfBuffForAoeProjectileMaxStacks;
        hero.GetAbility<Multishot>()?.DamageMultipliers.Add((now, _) => hero.Auras.HasAura(Buff, now) ? Constants.ChargesCooldownAndDurationDamageBonus : 1.0);
    }
}
