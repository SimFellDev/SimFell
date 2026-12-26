using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class FerventSupremacy : Talent
{
    public const double BuffSeconds = 15.0;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => t.Aura(SkystridersSupremacy.Buff).WithDuration(t.Of<Tuning>().BuffSeconds)
        .WithMaxStacks(t.Of<Tuning>().SelfBuffForAoeProjectileMaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<SkystridersSupremacy>() is not { } supremacy) return;
        supremacy.AddCooldownPostAdditive(-Tuned.ChargesCooldownAndDurationCooldownReductionInSeconds);
        supremacy.CastBuff = Buff;
        supremacy.ChargesGranted = Tuned.SelfBuffForAoeProjectileMaxStacks;
        hero.GetAbility<Multishot>()?.DamageMultipliers.Add((now, _) => hero.Auras.HasAura(Buff, now) ? Tuned.ChargesCooldownAndDurationDamageBonus : 1.0);
    }
}
