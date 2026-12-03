using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class DryadsHaven : Legendary
{
    public const int ReductionEffectId = 2468;

    public static readonly AuraDef Reduction = AuraDef.Effect("Dryad's Haven", ReductionEffectId, Heroes.Sylvie.Abilities.SafeHaven.AbilityDuration,
        modifiers: [StatModifier.Add(StatType.PhysicalDamageReduction, Constants.IncreasedDamageReductionDamageReductionMultiplier),
            StatModifier.Add(StatType.MagicDamageReduction, Constants.IncreasedDamageReductionDamageReductionMultiplier)]);

    public override void Bind(Hero hero)
    {
        if (hero is not Sylvie sylvie) return;
        sylvie.LifePetal.CritChanceBonus += Constants.PlacedAoeBuffTalentHealingTotemIncreasedCritChance;
        sylvie.SafeHaven.Covered += (ctx, member) => hero.ApplyMemberAura(member, Reduction, ctx.CurrentTime);
        sylvie.SafeHaven.Ended += ctx => sylvie.LifePetal.Sprout(ctx);
    }
}
