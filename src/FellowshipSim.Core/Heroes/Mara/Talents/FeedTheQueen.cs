using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class FeedTheQueen : Talent
{
    public const int EffectId = 2195;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, EffectId, Constants.HeavyAttackSpenderDamageIncreaseDuration, Constants.HeavyAttackSpenderDamageIncreaseMaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        foreach (var blades in hero.Abilities.OfType<SkitteringBlades>())
        {
            blades.Hit += (in hit) => hero.Auras.Apply(Buff, hit.Timestamp);
        }
        hero.GetAbility<QueensFang>()?.OwnHitMultipliers.Add(ctx =>
        {
            int stacks = hero.Auras.GetStacks(Buff, ctx.CurrentTime);
            if (stacks == 0) return 1.0;
            hero.Auras.Remove(Buff, ctx.CurrentTime);
            return 1.0 + Constants.AoeAttackBuilderTalentHeavyAttackSpenderDamageIncreaseDamageMultiplierPerStack * stacks;
        });
    }
}
