using FellowshipSim.Core.Heroes.Sylvie;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 526: "Your Safe Haven now grants 10% damage reduction to affected players and causes a Life Petal to spawn at
/// the center once Safe Haven expires. All your Life Petal healing has +30% critical strike chance." The reduction is effect
/// 2468 (PhysicalDamageReduction and MagicDamageReduction +0.1) on each member Safe Haven covers, for its 15 s.
/// </summary>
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
