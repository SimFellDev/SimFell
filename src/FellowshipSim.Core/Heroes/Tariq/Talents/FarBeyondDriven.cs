using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class FarBeyondDriven : Talent
{
    public const int EffectId = 1744;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Far Beyond Driven", EffectId,
        t.Of<Tuning>().TalentAutoAttackBuffDurationalStatBonusDuration, t.Of<Tuning>().TalentAutoAttackBuffDurationalStatBonusMaxStacks,
        StatModifier.Add(StatType.Spirit, t.Of<Tuning>().TalentAutoAttackBuffDurationalStatBonusStatIncrease)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<HeavyStrike>() is { } heavyStrike) heavyStrike.Struck += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
