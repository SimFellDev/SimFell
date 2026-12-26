namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class ShieldThrow : HelenaAbility
{
    public const double FirstHitSeconds = 0.3;
    public const double ShockwaveReductionSeconds = 3.0;

    public static readonly ProcKey BounceProcKey = ProcKey.Of("shield_throw_bounce");

    public static readonly ProcKey FirstHitProcKey = ProcKey.Of("shield_throw_first_hit");

    public List<Func<SimulationContext, double>> FirstHitMultipliers { get; } = new();

    public event Action<SimulationContext, EnemyTarget, double>? FirstHitLanded;

    public event Action<SimulationContext>? Thrown;

    public ShieldThrow(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(Shockwave), tuned.ShockwaveReductionSeconds));
        owner.OnDamageDealtBy(DamageLogId, (in DamageContext hit) =>
        {
            if (hit.SimContext is { } ctx && hit.Amount > 0)
                owner.GainResource(Helena.Toughness, Tuned.ToughnessFromDamageDealtScaler * hit.Amount / owner.ToughnessMaximum(ctx.CurrentTime) * Helena.Toughness.Max, ctx);
        });
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var castMultiplier = CastDamageMultiplier;
        var castCrit = CurrentCast?.CritChance ?? 0.0;
        var firstMultiplier = 1.0;
        foreach (var multiplier in FirstHitMultipliers) firstMultiplier *= multiplier(ctx);
        ctx.Schedule(SimTime.FromSeconds(Tuned.FirstHitSeconds), c =>
        {
            if (FirstTarget(c, target) is not { } first) return;
            var struck = new List<EnemyTarget> { first };
            DealDamage(c, first, damageMultiplier: firstMultiplier * castMultiplier, extraCritChance: castCrit, onLanded: (cc, dealt) =>
            {
                FirstHitLanded?.Invoke(cc, first, dealt);
                Bounce(cc, struck, castMultiplier, castCrit);
            });
        }, Name);
        ApplyVeteranOfWar(ctx);
        Thrown?.Invoke(ctx);
    }

    private EnemyTarget? FirstTarget(SimulationContext ctx, EnemyTarget target)
    {
        if (target is { IsSleeping: false } && ctx.Outcomes.RollProc(FirstHitProcKey, 1.0, ctx, target)) return target;
        var enemies = Enemies(ctx, target);
        for (var i = 0; i < enemies.Count; i++)
        {
            if (enemies[i] != target && ctx.Outcomes.RollProc(FirstHitProcKey, 1.0, ctx, enemies[i])) return enemies[i];
        }
        return null;
    }

    private void Bounce(SimulationContext ctx, List<EnemyTarget> struck, double castMultiplier, double castCrit)
    {
        if (struck.Count > Tuned.MaxNumBounces) return;
        var others = ctx.ActiveEnemies.Where(e => !struck.Contains(e)).ToList();
        if (others.Count == 0 || ctx.Outcomes.ChooseTarget(DamageLogId, others, ctx) is not { } next) return;
        if (!ctx.Outcomes.RollProc(BounceProcKey, 1.0, ctx, next)) return;
        struck.Add(next);
        DealDamage(ctx, next, damageMultiplier: castMultiplier, extraCritChance: castCrit, onLanded: (c, _) => Bounce(c, struck, castMultiplier, castCrit));
    }
}
