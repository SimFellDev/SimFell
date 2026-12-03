namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SkyCrash : XavianAbility
{
    public const double DamageDelaySeconds = 0.17;

    public event Action<SimulationContext>? Crashed;

    public SkyCrash(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AoeDamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
        AoeTargetThreshold = Constants.AoeDamageScalingTargetCountThreshold;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        ctx.Schedule(SimTime.FromSeconds(DamageDelaySeconds), c =>
        {
            if (c.ActiveEnemies.Count > 0) DealAoeDamage(c, c.ActiveEnemies);
            Crashed?.Invoke(c);
        }, AbilityName);
    }
}
