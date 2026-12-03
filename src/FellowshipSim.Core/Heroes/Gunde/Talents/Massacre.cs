using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class Massacre : Talent
{
    public const int EffectId = 3211;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, EffectId, Constants.StacksToHasteDuration, Constants.StacksToHasteMaxStacks,
        StatModifier.Add(StatType.Spirit, Constants.StacksToHasteAdditionalHastePerStack));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<Slaughter>()!.Consumed += (ctx, stacks) =>
            hero.Auras.Apply(Buff, ctx.CurrentTime, stacks: Math.Min(stacks, Constants.StacksToHasteMaxStacks));
    }
}
