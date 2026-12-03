namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class AmendFate : AeonaAbility
{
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
        var member = Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..] ? logged : CastTargetMember(ctx);
        double cleansed = StaggerCleanse.Cleanse(ctx, Aeona, this, member, Constants.StaggerRemovalIntCoefficient,
            Constants.StaggerRemovalSpreadMin, Constants.StaggerRemovalSpreadMax, Constants.StaggerRemovalPercentageToManaGainedManaFactor,
            Constants.StaggerToHealMultiplier);
        Amended?.Invoke(ctx, member, cleansed);
    }
}
