namespace FellowshipSim.Core.Customization.Legendaries;

public partial class DrenchedInBlood : Legendary
{
    public const int BuffEffectId = 2262;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Drenched in Blood", BuffEffectId, t.Of<Tuning>().BuffDuration,
        modifiers: StatModifier.Add(StatType.Expertise, t.Of<Tuning>().BuffAdditionalExpertise)));

    public override void Bind(Hero hero) => hero.OnSpiritRefund += (_, _, ctx) => hero.Auras.Apply(Buff, ctx.CurrentTime);
}
