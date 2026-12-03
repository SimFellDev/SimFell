namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class UnfoldingDoom : AeonaAbility
{
    public const int DebuffEffectId = 2624;

    public const double DamageTakenMultiplier = 1.2;

    public const double DebuffSeconds = 20.0;

    public static readonly AuraDef Debuff = AuraDef.Effect(AbilityName, DebuffEffectId, DebuffSeconds);

    public double DebuffDurationSeconds { get; set; } = DebuffSeconds;

    public event Action<SimulationContext>? Cast;

    public event Action<SimulationContext, EnemyTarget>? Doomed;

    public UnfoldingDoom(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        Dealt += (ctx, target, dealt, crit) =>
        {
            GainChrona(ctx, crit, Constants.ResourceGain, Constants.ResourceGainCrit, target);
            Aeona.Relay(ctx, this, dealt);
            target.Auras.Apply(Debuff.WithDuration(DebuffDurationSeconds), ctx.CurrentTime);
            Doomed?.Invoke(ctx, target);
        };
        owner.TargetDamageMultipliers.Add((enemy, now) => enemy.Auras.HasAura(Debuff, now) ? DamageTakenMultiplier : 1.0);
    }

    public void ScaleCooldown(double multiplier) => SetCooldown(AbilityCooldown * multiplier);

    public bool IsActive(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        foreach (var enemy in ctx.ActiveEnemies)
        {
            if (enemy.Auras.HasAura(Debuff, now)) return true;
        }
        return false;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        Cast?.Invoke(ctx);
        if (target is { IsSleeping: false }) DealReported(ctx, target);
    }
}
