namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SkyCrash : XavianAbility
{
    public const double DamageDelaySeconds = 0.17;

    public event Action<SimulationContext>? Crashed;

    public SkyCrash(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AoeDamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
        AoeTargetThreshold = tuned.AoeDamageScalingTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        ctx.Schedule(SimTime.FromSeconds(Tuned.DamageDelaySeconds), c =>
        {
            if (c.ActiveEnemies.Count > 0) DealAoeDamage(c, c.ActiveEnemies);
            Crashed?.Invoke(c);
        }, AbilityName);
    }
}
