using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class DryadsHaven : Legendary
{
    public const int ReductionEffectId = 2468;

    public static readonly AuraDef Reduction = AuraDef.Tuned(t => AuraDef.Effect("Dryad's Haven", ReductionEffectId,
        t.Of<Heroes.Sylvie.Abilities.SafeHaven.Tuning>().AbilityDuration,
        modifiers:
        [
            StatModifier.Add(StatType.PhysicalDamageReduction, t.Of<Tuning>().IncreasedDamageReductionDamageReductionMultiplier),
            StatModifier.Add(StatType.MagicDamageReduction, t.Of<Tuning>().IncreasedDamageReductionDamageReductionMultiplier),
        ]));

    public override void Bind(Hero hero)
    {
        if (hero is not Sylvie sylvie) return;
        sylvie.LifePetal.CritChanceBonus += Tuned.PlacedAoeBuffTalentHealingTotemIncreasedCritChance;
        sylvie.SafeHaven.Covered += (ctx, member) => hero.ApplyMemberAura(member, Reduction, ctx.CurrentTime);
        sylvie.SafeHaven.Ended += ctx => sylvie.LifePetal.Sprout(ctx);
    }
}
