namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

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
