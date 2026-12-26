namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class RestoreContinuity : AeonaAbility
{
    public RestoreContinuity(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ChronaCost = Math.Round(owner.Tuned.HeroMaxResources * Tunings.Of<Tuning>().ResourceCostInPercentage);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++)
        {
            StaggerCleanse.Cleanse(ctx, Aeona, this, party[i], Tuned.StaggerRemovalIntCoefficient,
                Tuned.StaggerRemovalSpreadMin, Tuned.StaggerRemovalSpreadMax, Tuned.StaggerRemovalPercentageToManaGainedManaFactor,
                Tuned.StaggerToHealMultiplier);
        }
    }
}
