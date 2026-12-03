namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public abstract class GundeAbility : Ability
{
    protected GundeAbility(Gunde owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Gunde Gunde => (Gunde)Owner;

    public double RendShare { get; protected set; }

    public double RendShareScaler { get; protected set; } = 1.0;

    public virtual bool TakesRendEmpowerments => RendShare > 0.0;

    public event Action<SimulationContext>? Pulsed;

    protected RendCast BeginRend(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        double share = RendShare;
        if (TakesRendEmpowerments && Gunde.Auras.HasAura(BloodArc.SerratedEdge, now))
        {
            share += Gunde.SerratedEdgeShare;
            Gunde.Auras.Remove(BloodArc.SerratedEdge, now);
        }
        double multiplier = 1.0;
        if (TakesRendEmpowerments)
        {
            foreach (var empower in Gunde.RendCastMultipliers) multiplier *= empower(ctx, this);
        }
        return new RendCast(Gunde, share, RendShareScaler, multiplier);
    }

    protected void RendingPulse(SimulationContext ctx, RendCast rend, IReadOnlyList<EnemyTarget> targets, double damageMultiplier = 1.0,
        Func<EnemyTarget, double>? extraCritChance = null, Action<SimulationContext, EnemyTarget, double>? onLanded = null)
    {
        if (targets.Count == 0) return;
        double multiplier = damageMultiplier * rend.DamageMultiplier;
        if (AoeTargetThreshold > 0 && targets.Count > AoeTargetThreshold) multiplier *= Math.Sqrt(AoeTargetThreshold / targets.Count);
        for (int i = 0; i < targets.Count; i++)
        {
            var target = targets[i];
            DealDamage(ctx, target, damageMultiplier: multiplier, extraCritChance: extraCritChance?.Invoke(target) ?? 0.0,
                onLanded: (c, dealt) =>
                {
                    rend.Landed(c, target, dealt);
                    onLanded?.Invoke(c, target, dealt);
                });
        }
        Pulsed?.Invoke(ctx);
        if (TakesRendEmpowerments) Gunde.RaiseRendPulse(ctx, this);
    }

    protected IReadOnlyList<EnemyTarget> AreaTargets(SimulationContext ctx, EnemyTarget target)
    {
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        return ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
    }

    protected static IReadOnlyList<EnemyTarget> Single(EnemyTarget target) => target is { IsSleeping: false } ? [target] : [];
}

public sealed class RendCast(Gunde gunde, double share, double scaler = 1.0, double damageMultiplier = 1.0)
{
    private bool _landed;

    public double DamageMultiplier { get; } = damageMultiplier;

    public double ShareAt(SimTime now)
    {
        double total = share;
        foreach (var bonus in gunde.RendShareBonuses) total += bonus(now);
        return total * scaler;
    }

    public void Landed(SimulationContext ctx, EnemyTarget target, double dealt)
    {
        if (dealt <= 0.0) return;
        if (!_landed)
        {
            _landed = true;
            gunde.RendCastLanded(ctx);
        }
        gunde.Rend.Apply(ctx, target, dealt * ShareAt(ctx.CurrentTime));
    }
}
