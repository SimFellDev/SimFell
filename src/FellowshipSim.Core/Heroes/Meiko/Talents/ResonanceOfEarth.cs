using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class ResonanceOfEarth : Talent
{
    public const int BuffEffectId = 1512;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().IncomingDamageMultiplierDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().IncomingDamageMultiplierDamageMultiplier)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<StoneShield>() is not { } stoneShield) return;
        stoneShield.Activated += ctx => hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
