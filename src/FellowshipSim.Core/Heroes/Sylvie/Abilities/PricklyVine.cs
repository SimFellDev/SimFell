namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class PricklyVine : SylvieAbility
{
    public const int VineEffectId = 1440;

    public const double VineSeconds = 27;

    public const double ThrowPeriod = 3;

    public const double FlutterflyHealingPerVine = 0.03;

    public const int Boomshrooms = 1;

    public List<Func<SimulationContext, double>> ThrowMultipliers { get; } = new();

    public event Action<SimulationContext>? Thrown;

    public event Action<SimulationContext>? Withered;

    public PricklyVine(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.ProjectileTurretDamageIntellectCoefficient;
        ManaCost = tuned.AbilityCost;
        SetCooldown(AbilityCooldown, AbilityCharges);
        DamageLogId = LogIds.Effect(VineEffectId);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Spawn(ctx, target);
    }

    public double ThrowingSeconds => Tuned.VineSeconds + 1;

    public const double WitherSeconds = 2;

    public void Spawn(SimulationContext ctx, EnemyTarget? target)
    {
        var withers = ctx.CurrentTime + SimTime.FromSeconds(Tuned.FirstThrowSeconds + ThrowingSeconds);
        var vine = new PricklyVineSpawn(withers + SimTime.FromSeconds(Tuned.WitherSeconds)) { WitherStarts = withers };
        Sylvie.Garden.AddVine(vine);
        var first = target;
        var haste = 1.0 + Owner.GetHaste(ctx.CurrentTime);
        vine.FirstThrow = ctx.Schedule(SimTime.FromSeconds(Tuned.FirstThrowSeconds), c =>
            vine.Throws = PeriodicEffect.Begin(c, Name, ThrowingSeconds, Tuned.ThrowPeriod, tickOnStart: true, partialFinalTick: false,
                onTick: (t, _) => Throw(t, ref first, haste),
                onEnd: (t, stopped) => { if (!stopped) Wither(t); }, damageLogId: DamageLogId), Name);
    }

    public bool Command(SimulationContext ctx, double seconds)
    {
        if (Sylvie.Garden.FirstUncommandedVine(ctx.CurrentTime) is not { } vine) return false;
        vine.Commanded = true;
        vine.FirstThrow.Cancel();
        vine.Throws?.Stop(ctx);
        var withers = ctx.CurrentTime + SimTime.FromSeconds(seconds);
        vine.WitherStarts = withers;
        vine.Ends = withers + SimTime.FromSeconds(Tuned.WitherSeconds);
        ctx.ScheduleAt(withers, Wither, "Prickly Vine withers");
        return true;
    }

    public const double FirstThrowSeconds = 1.6;

    private void Throw(SimulationContext ctx, ref EnemyTarget? target, double haste)
    {
        if (Owner.FollowsLog && ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemies, ctx) is [var logged, ..]) target = logged;
        if (target is not { IsSleeping: false } || !ctx.ActiveEnemies.Contains(target))
            target = Owner.CurrentTarget is { IsSleeping: false } current && ctx.ActiveEnemies.Contains(current) ? current
                : ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies[0] : null;
        if (target == null) return;
        var factor = haste;
        for (var i = 0; i < ThrowMultipliers.Count; i++) factor *= ThrowMultipliers[i](ctx);
        DealDamage(ctx, target, factor);
        Thrown?.Invoke(ctx);
    }

    private void Wither(SimulationContext ctx)
    {
        Withered?.Invoke(ctx);
        ctx.Schedule(SimTime.FromSeconds(Tuned.WitherSeconds), c => Sylvie.Shroomsplosion.Bud(c, Tuned.Boomshrooms), "Prickly Vine destroyed");
    }
}
