namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class HasteningDoom : Talent
{
    public const int BuffEffectId = 2822;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        modifiers: StatModifier.Add(StatType.Haste, t.Of<Tuning>().InstigatorBuffAdditionalHaste)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var buff = hero.Tunings.Aura(Buff);
        aeona.UnfoldingDoom.Doomed += (ctx, _) =>
            aeona.Auras.Apply(buff.WithDuration(aeona.UnfoldingDoom.DebuffDurationSeconds), ctx.CurrentTime);
    }
}
