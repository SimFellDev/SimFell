namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class LeapSmash : TariqAbility
{
    public const double AddedCritChance = 0.40;
    public const double LandingSeconds = 0.30;

    public event Action<SimulationContext, IReadOnlyList<EnemyTarget>>? Smashed;

    public LeapSmash(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = Constants.TargetThresholdForDamageScale;
        CritChanceBonus = AddedCritChance;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        ctx.Schedule(SimTime.FromSeconds(LandingSeconds), c =>
        {
            var struck = c.Outcomes.SelectTargets(DamageLogId, WildSwing.AreaAround(c, target), c);
            DealToEach(c, struck, Constants.TargetThresholdForDamageScale);
            Smashed?.Invoke(c, struck);
        }, Name);
    }
}
