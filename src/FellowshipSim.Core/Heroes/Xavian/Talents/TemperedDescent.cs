using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class TemperedDescent : Talent
{
    public const int BuffEffectId = 2646;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId, t.Of<Tuning>().MoveSpeedAndArmorBuffProcDuration,
        modifiers: StatModifier.More(StatType.Armor, t.Of<Tuning>().MoveSpeedAndArmorBuffArmorScaler)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) =>
        hero.GetAbility<SkyCrash>()!.Crashed += ctx => hero.Auras.Apply(Buff, ctx.CurrentTime);
}
