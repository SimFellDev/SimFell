namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class Multishot : ElarionAbility
{
    public const double EmpoweredCostMultiplier = 0.5;
    public const int EmpoweredMinimumArrows = 3;

    public List<EmpoweringBuff> EmpoweringBuffs { get; } = new();

    public List<Func<SimTime, bool, double>> DamageMultipliers { get; } = new();

    public event Action<SimulationContext, bool>? Cast;

    public Multishot(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AgilityCoefficient;
        FocusCost = AbilityCost;
        AoeTargetThreshold = Constants.TargetCountThreshold;
    }

    public sealed record EmpoweringBuff(Func<SimTime, bool> IsUp, Action<SimTime> Use);

    public bool IsEmpowered(SimTime now) => EmpoweringBuffs.Any(b => b.IsUp(now));

    public override double CostAt(SimTime now) => base.CostAt(now) * (IsEmpowered(now) ? EmpoweredCostMultiplier : 1.0);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        Pay(ctx, CostAt(now));
        var empowering = EmpoweringBuffs.FirstOrDefault(b => b.IsUp(now));
        bool empowered = empowering != null;
        double multiplier = 1.0;
        foreach (var m in DamageMultipliers) multiplier *= m(now, empowered);
        empowering?.Use(now);
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        double falloff = struck.Count > Constants.TargetCountThreshold ? Math.Sqrt((double)Constants.TargetCountThreshold / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++) DealDamage(ctx, struck[i], damageMultiplier: multiplier * falloff);
        if (empowered && struck.Count > 0)
        {
            for (int i = struck.Count; i < EmpoweredMinimumArrows; i++) DealDamage(ctx, struck[i % struck.Count], damageMultiplier: multiplier);
        }
        Cast?.Invoke(ctx, empowered);
    }
}
