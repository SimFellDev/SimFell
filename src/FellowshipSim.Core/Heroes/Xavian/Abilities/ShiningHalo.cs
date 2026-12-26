namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class ShiningHalo : XavianAbility
{
    public const double BrillianceSeconds = 2.0;

    public const int BuffEffectId = 2569;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().SelfIncomingDamageMultiplier)));

    public double BonusDurationSeconds { get; set; }

    public List<Func<SimulationContext, double>> CastDamageMultipliers { get; } = new();

    public event Action<SimulationContext>? Placed;

    public event Action<SimulationContext>? Ended;

    private SimTime _endsAt = SimTime.Zero;
    private int _halo;

    public ShiningHalo(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown);
        ManaCost = tuned.AbilityCost;
        IgnoresGcd = true;
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
    }

    public bool IsActive(SimTime now) => now <= _endsAt && _halo > 0;

    public override void Connect()
    {
        Xavian.BrilliantFlash.Flashed += (ctx, _) => Extend(ctx, Tuned.BrillianceSeconds);
    }

    public void Extend(SimulationContext ctx, double seconds)
    {
        if (IsActive(ctx.CurrentTime)) _endsAt += SimTime.FromSeconds(seconds);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        var now = ctx.CurrentTime;
        var multiplier = 1.0;
        foreach (var castMultiplier in CastDamageMultipliers) multiplier *= castMultiplier(ctx);
        _snapshot = new SimulationContext.HitNumbers(BaseDamage(ctx, null, multiplier), Owner.CritChance(now) + CritChanceBonus,
            CritMultiplierAt(now));
        Placed?.Invoke(ctx);
        var halo = ++_halo;
        _endsAt = now + SimTime.FromSeconds(Tuned.AoeDuration + BonusDurationSeconds);
        Xavian.Auras.Apply(Buff, now);
        Pulse(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);

        void Next(SimulationContext haloContext)
        {
            if (halo != _halo) return;
            if (haloContext.CurrentTime > _endsAt)
            {
                haloContext.Player.Auras.Remove(Buff, haloContext.CurrentTime);
                Ended?.Invoke(haloContext);
                return;
            }
            Pulse(haloContext);
            haloContext.Schedule(SimTime.FromSeconds(Tuned.AoePeriod), Next, AbilityName);
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.AoePeriod), Next, AbilityName);
    }

    private void Pulse(SimulationContext ctx)
    {
        if (ctx.ActiveEnemies.Count == 0) return;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemies, ctx);
        var falloff = Falloff(struck.Count, Tuned.DamageScalingTargetCountThreshold);
        var now = ctx.CurrentTime;
        var total = 0.0;
        for (var i = 0; i < struck.Count; i++)
        {
            var enemy = struck[i];
            total += ctx.ApplyDamage(Owner, enemy, _snapshot.BaseDamage * falloff * Owner.DamageMultiplierAgainst(enemy, now), DamageLogId, TallyName,
                canCrit: true, _snapshot.CritChance, _snapshot.CritMultiplier);
        }
        Pulsed?.Invoke(ctx, total);
    }

    public event Action<SimulationContext, double>? Pulsed;

    private SimulationContext.HitNumbers _snapshot;

    public void ResetState()
    {
        _endsAt = SimTime.Zero;
        _halo = 0;
        _snapshot = default;
    }
}
