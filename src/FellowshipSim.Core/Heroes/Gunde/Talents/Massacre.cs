using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class Massacre : Talent
{
    public const int EffectId = 3211;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId, t.Of<Tuning>().StacksToHasteDuration,
        t.Of<Tuning>().StacksToHasteMaxStacks, StatModifier.Add(StatType.Spirit, t.Of<Tuning>().StacksToHasteAdditionalHastePerStack)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<Slaughter>()!.Consumed += (ctx, stacks) =>
        {
            var gained = Math.Min(stacks, Tuned.StacksToHasteMaxStacks);
            if (gained > 0) hero.Auras.Apply(Buff, ctx.CurrentTime, stacks: gained);
        };
    }
}
