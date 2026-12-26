namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class LeapSmash : TariqAbility
{
    public const double AddedCritChance = 0.40;
    public const double LandingSeconds = 0.30;

    public event Action<SimulationContext, IReadOnlyList<EnemyTarget>>? Smashed;

    public LeapSmash(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = tuned.TargetThresholdForDamageScale;
        CritChanceBonus = tuned.AddedCritChance;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        ctx.Schedule(SimTime.FromSeconds(Tuned.LandingSeconds), c =>
        {
            var struck = c.Outcomes.SelectTargets(DamageLogId, WildSwing.AreaAround(c, target), c);
            DealToEach(c, struck, Tuned.TargetThresholdForDamageScale);
            Smashed?.Invoke(c, struck);
        }, Name);
    }
}
