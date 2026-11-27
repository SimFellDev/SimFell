namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1964: "Redesign an ally's fate as it unfolds, instantly cleansing target ally of up to (787.5% of Intellect)
/// accumulated stagger stored in Aura of Deferred Fate. Amend Fate heals the target for 200% of the amount cleansed.
/// CONVERGING TIMELINES ... Generates Mana based on the amount of Stagger cleansed." Instant, 30 Chrona: Round(MaxResources ×
/// <c>Constants.ResourceCostInPercentage</c>) (game data <c>GMMC_Lisa_ResourceManager</c> on effect 2741). The heal is effect
/// 2740 under the ability's ID (<see cref="StaggerCleanse"/>). Its target is the member the cast names (the hero's when none).
/// </summary>
public partial class AmendFate : AeonaAbility
{
    /// <summary>Raised as a cast cleanses its member (Resonant Fate), with the amount cleansed.</summary>
    public event Action<SimulationContext, PartyMember, double>? Amended;

    public AmendFate(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ChronaCost = Math.Round(HeroMaxChrona * Constants.ResourceCostInPercentage);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    private static double HeroMaxChrona => Aeona.HeroMaxResources;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        // The log's cast names no target, so a replay takes the member of the cast's heal.
        var member = Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..] ? logged : CastTargetMember(ctx);
        double cleansed = StaggerCleanse.Cleanse(ctx, Aeona, this, member, Constants.StaggerRemovalIntCoefficient,
            Constants.StaggerRemovalSpreadMin, Constants.StaggerRemovalSpreadMax, Constants.StaggerRemovalPercentageToManaGainedManaFactor,
            Constants.StaggerToHealMultiplier);
        Amended?.Invoke(ctx, member, cleansed);
    }
}
