namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public abstract class DamageOverTime : Ability
{
    protected DamageOverTime(Ardeos owner, int effectId, string name, double periodSeconds, double durationSeconds, DotStacking stacking)
        : base(owner, LogIds.Effect(effectId), name)
    {
        BasePeriod = periodSeconds;
        Duration = durationSeconds;
        Stacking = stacking;
        TicksScaleWithHaste = stacking != DotStacking.Accumulate;
        Debuff = AuraDef.Effect(name, effectId, maxStacks: 99);
        AplSlug = string.Intern(APL.AplNames.Slug(name));
        owner.AddDot(this);
    }

    public string AplSlug { get; }

    public double BasePeriod { get; }

    public double Duration { get; set; }

    public DotStacking Stacking { get; }

    public double RefreshCarryoverFraction { get; protected set; }

    public bool TicksScaleWithHaste { get; protected set; }

    public double BaseTicks => Duration / BasePeriod;

    public int MaxStacks { get; protected set; } = 1;

    public double CindersPerTick { get; protected set; }

    public bool TicksCanCrit { get; set; } = true;

    public bool PartialFinalTick { get; protected set; } = true;

    public AuraDef Debuff { get; }

    public List<Func<SimulationContext, DotInstance, double>> TickCritChanceBonuses { get; } = new();

    public event Action<SimulationContext, DotInstance, double>? Ticked;

    private Ardeos Ardeos => (Ardeos)Owner;

    public virtual double StackMultiplier(DotInstance dot) => 1.0;

    public virtual double TickDamage(SimulationContext ctx, DotInstance dot) =>
        Stacking == DotStacking.Accumulate ? dot.TickAmount : BaseDamage(ctx, dot.Target, StackMultiplier(dot));

    public double DamagePerSecond(SimulationContext ctx, DotInstance dot) =>
        TickDamage(ctx, dot) * Ardeos.Dots.Rate(this, ctx.CurrentTime) / BasePeriod;

    internal void Tick(SimulationContext ctx, DotInstance dot, double fraction)
    {
        var now = ctx.CurrentTime;
        var target = dot.Target;
        if (CindersPerTick > 0) Ardeos.GainCinders(TickCinders(ctx, dot, fraction), ctx, target);
        double extraCrit = 0.0;
        foreach (var bonus in TickCritChanceBonuses) extraCrit += bonus(ctx, dot);
        if (Stacking == DotStacking.Accumulate)
        {
            double amount = dot.TickAmount * fraction;
            double critChance = Owner.CritChanceAgainst(target, now) + CritChanceBonus + extraCrit;
            double critMultiplier = CritMultiplierAt(now);
            ctx.ApplyDamage(Owner, target, DamageLogId, Name, TicksCanCrit, _ => new SimulationContext.HitNumbers(amount, critChance, critMultiplier));
        }
        else
        {
            DealDamage(ctx, target, damageMultiplier: fraction * StackMultiplier(dot), canCrit: TicksCanCrit, extraCritChance: extraCrit);
        }
        dot.Ticks++;
        Ticked?.Invoke(ctx, dot, fraction);
    }

    protected virtual double TickCinders(SimulationContext ctx, DotInstance dot, double fraction) =>
        CindersPerTick * dot.CinderScale * fraction / (TicksScaleWithHaste ? 1.0 + Owner.GetHaste(ctx.CurrentTime) : 1.0);

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
