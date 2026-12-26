namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class ShatterEarth : MeikoAbility
{
    public const double Coefficient = 7.46;
    public const double LeapSeconds = 0.3;

    public event Action<SimulationContext, EnemyTarget>? Slammed;

    public ShatterEarth(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Coefficient;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = Tunings.Of<Tuning>().TargetCountDamageScalingThreshold;
        Quake = new ShatterEarthQuake(owner);
    }

    public ShatterEarthQuake Quake { get; }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Slammed?.Invoke(ctx, target);
        ctx.Schedule(SimTime.FromSeconds(Tuned.LeapSeconds), c =>
        {
            var struck = c.Outcomes.SelectTargets(DamageLogId, c.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : c.ActiveEnemies, c);
            var falloff = struck.Count > AoeTargetThreshold ? Math.Sqrt(AoeTargetThreshold / struck.Count) : 1.0;
            for (var i = 0; i < struck.Count; i++) DealDamage(c, struck[i], falloff);
            Quake.Begin(c, struck);
        }, AbilityName);
    }
}
