namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class AmendFate : AeonaAbility
{
    public event Action<SimulationContext, PartyMember, double>? Amended;

    public AmendFate(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ChronaCost = Math.Round(owner.Tuned.HeroMaxResources * Tunings.Of<Tuning>().ResourceCostInPercentage);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        var member = Owner.FollowsLog && ctx.Outcomes.SelectMembers(Id, ctx.Party, 1, ctx) is [var logged, ..] ? logged : CastTargetMember(ctx);
        var cleansed = StaggerCleanse.Cleanse(ctx, Aeona, this, member, Tuned.StaggerRemovalIntCoefficient,
            Tuned.StaggerRemovalSpreadMin, Tuned.StaggerRemovalSpreadMax, Tuned.StaggerRemovalPercentageToManaGainedManaFactor,
            Tuned.StaggerToHealMultiplier);
        Amended?.Invoke(ctx, member, cleansed);
    }
}
