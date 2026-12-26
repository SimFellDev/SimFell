namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class MagicWard : Talent
{
    public const int BuffEffectId = 2650;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().MagicDamageReductionBuffDuration,
        modifiers: StatModifier.More(StatType.MagicalIncomingDamageMultiplier, t.Of<Tuning>().MagicDamageReductionBuffIncomingMagicDamageMultiplier)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        ((Xavian)hero).SolarShield.Shielded += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
}
