namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class IceComet : RimeAbility
{
    public const int DamageId = 2227;

    public const double ImpactDelayFixedSeconds = 0.30;
    public const double ImpactDelayHastedSeconds = 1.0;

    public event Action<SimulationContext, EnemyTarget>? Struck;

    public IceComet(Rime owner) : this(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageIntellectCoefficient;
        AoeTargetThreshold = tuned.TargetCountThreshold;
        DamageLogId = DamageId;
    }

    protected IceComet(Rime owner, int id, string name) : base(owner, id, name, AbilityCategory)
    {
        TargetedOffensive = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal) =>
        MeetsRequirements(explain, out refusal) && base.CanCast(ctx, explain, out refusal);

    protected virtual bool MeetsRequirements(bool explain, out CastRefusal refusal)
    {
        if (Rime.HasIcyTalons)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} is replaced by Rising Talons (Icy Talons)" : null);
            return false;
        }
        if (!Rime.HasWinterOrbs(Tuned.AbilityCost))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Tuned.AbilityCost} Winter Orbs (have {Rime.WinterOrbs})" : null);
            return false;
        }
        refusal = default;
        return true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Rime.SpendWinterOrbs(Tuned.AbilityCost, ctx);
        Launch(ctx, target, ImpactDelay(ctx), raisesStruck: true);
    }

    public void FreeCast(SimulationContext ctx, EnemyTarget target, object source, bool countsAsCast, double? impactDelaySeconds = null) =>
        ResolveCast(ctx, target, source, () => Launch(ctx, target, impactDelaySeconds ?? ImpactDelay(ctx), countsAsCast));

    private double ImpactDelay(SimulationContext ctx)
    {
        var hasted = Math.Max(0.0, Tuned.ImpactDelayHastedSeconds - (CurrentCast?.DelayReductionSeconds ?? 0.0));
        return Tuned.ImpactDelayFixedSeconds + hasted / (1.0 + Owner.GetHaste(ctx.CurrentTime));
    }

    private void Launch(SimulationContext ctx, EnemyTarget target, double delaySeconds, bool raisesStruck)
    {
        var now = ctx.CurrentTime;
        var damage = BaseDamage(ctx, null) * CastDamageMultiplier;
        var critChance = Owner.CritChance(now) + CritChanceBonus + (CurrentCast?.CritChance ?? 0.0);
        var critMultiplier = CritMultiplierAt(now);
        ctx.Schedule(SimTime.FromSeconds(delaySeconds), c =>
        {
            var impactCrit = 0.0;
            foreach (var bonus in ImpactCritChanceBonuses) impactCrit += bonus(c);
            Impact(c, target, damage, critChance + impactCrit, critMultiplier, fixedFalloff: null);
            if (raisesStruck) RaiseStruck(c, target);
        }, Name);
    }

    public List<Func<SimulationContext, double>> ImpactCritChanceBonuses { get; } = new();

    protected void RaiseStruck(SimulationContext ctx, EnemyTarget target)
    {
        if (target != null) Struck?.Invoke(ctx, target);
    }

    protected void Impact(SimulationContext ctx, EnemyTarget target, double damage, double critChance, double critMultiplier, double? fixedFalloff)
    {
        var enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        var falloff = fixedFalloff ?? (AoeTargetThreshold > 0 && struck.Count > AoeTargetThreshold ? Math.Sqrt(AoeTargetThreshold / struck.Count) : 1.0);
        foreach (var enemy in struck)
        {
            var now = ctx.CurrentTime;
            ctx.ApplyDamage(Owner, enemy, damage * falloff * Owner.DamageMultiplierAgainst(enemy, now), DamageLogId, TallyName, canCrit: true,
                critChance + Owner.CritChanceAgainst(enemy, now) - Owner.CritChance(now), critMultiplier, snapshot: true);
        }
    }
}
