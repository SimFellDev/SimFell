namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class Apocalypse : ArdeosAbility
{
    public double CastTimeReductionSeconds { get; set; }

    public Apocalypse(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageIntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = tuned.DamageDamageScalingTargetCountThreshold;
        Hit += (in DamageContext hit) =>
        {
            if (hit.Target != null && hit.SimContext != null && _searingBlaze != null) owner.Dots.Apply(hit.SimContext, _searingBlaze, hit.Target);
        };
    }

    public void AddCharges(int charges) => ChangeCooldown(addedCharges: charges);

    private SearingBlazeDot? _searingBlaze;

    public override void Connect() => _searingBlaze = Ardeos.GetAbility<SearingBlaze>()?.Dot;

    public override SimTime GetAdjustedCastTime(SimTime now = default) =>
        SimTime.FromSeconds(Math.Max(0.0, CastTime.TotalSeconds - CastTimeReductionSeconds) / (1.0 + Owner.GetHaste(now)));

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var enemies = ctx.ActiveEnemies.Count == 0 && target != null ? [target] : ctx.ActiveEnemies;
        DealAoeDamage(ctx, enemies);
    }
}
