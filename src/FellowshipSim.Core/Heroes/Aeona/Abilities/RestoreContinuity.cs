namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1973: "Rearrange the flow of events unfolding around you, instantly cleansing all allies of up to (572.7% of
/// Intellect) accumulated stagger stored in Aura of Deferred Fate. Restore Continuity heals each ally for 275% of the amount
/// cleansed. CONVERGING TIMELINES ... Generates Mana based on the amount of Stagger cleansed." Instant, 50 Chrona:
/// Round(MaxResources × <c>Constants.ResourceCostInPercentage</c>) (game data <c>GMMC_Lisa_ResourceManager</c> on effect 2750).
/// Each living member is cleansed and healed (effect 2749, under the ability's ID; <see cref="StaggerCleanse"/>). Combat
/// logs (PFtrX9RZJxmv1QfT fight 2 @ 42.585): one cast heals two members, the two with Stagger.
/// </summary>
public partial class RestoreContinuity : AeonaAbility
{
    public RestoreContinuity(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ChronaCost = Math.Round(Aeona.HeroMaxResources * Constants.ResourceCostInPercentage);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        var party = ctx.Party;
        for (int i = 0; i < party.Count; i++)
        {
            StaggerCleanse.Cleanse(ctx, Aeona, this, party[i], Constants.StaggerRemovalIntCoefficient,
                Constants.StaggerRemovalSpreadMin, Constants.StaggerRemovalSpreadMax, Constants.StaggerRemovalPercentageToManaGainedManaFactor,
                Constants.StaggerToHealMultiplier);
        }
    }
}
