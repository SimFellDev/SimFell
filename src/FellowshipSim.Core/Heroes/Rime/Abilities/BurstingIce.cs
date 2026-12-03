using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class BurstingIce : RimeAbility
{
    public const int DebuffEffectId = 1395;
    public const int PulseEffectId = 1396;
    public const int WintersEmbraceEffectId = 2303;

    public static readonly AuraDef Debuff = AuraDef.Effect("Bursting Ice", DebuffEffectId, Constants.AoeDuration);

    public static readonly AuraDef WintersEmbrace = AuraDef.Effect("Winter's Embrace", WintersEmbraceEffectId,
        modifiers: StatModifier.More(StatType.DamageScale, Constants.BuffWhileActiveDamageScaleOtherAbilities));

    private int _activeDebuffs;

    public double BonusDurationSeconds
    {
        get;
        set
        {
            field = value;
            _debuff = value > 0 ? Debuff.WithDuration(Duration) : Debuff;
        }
    }

    public double Duration => Constants.AoeDuration + BonusDurationSeconds;

    private AuraDef _debuff = Debuff;

    public List<Func<SimulationContext, double>> PulseDamageMultipliers { get; } = new();

    public event Action<SimulationContext>? Pulsed;

    public BurstingIce(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AoeDamageIntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = Constants.DamageScalingTargetCountThreshold;
        DamageLogId = LogIds.Effect(PulseEffectId);
    }

    public void DealPulse(SimulationContext ctx, EnemyTarget? target, double fraction = 1.0)
    {
        var hero = Rime;
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && target != null ? [target] : ctx.ActiveEnemies;

        double multiplier = fraction;
        foreach (var pulseMultiplier in PulseDamageMultipliers) multiplier *= pulseMultiplier(ctx);
        double dealt = DealAoeDamage(ctx, enemies, damageMultiplier: multiplier);
        if (dealt > 0) hero.AddAnima(Constants.ResourceGainPerHit, ctx, target);
        Pulsed?.Invoke(ctx);
    }

    protected override double DamageScaleFor(SimulationContext ctx)
    {
        double scale = Owner.DamageScale(ctx.CurrentTime);
        if (Rime.Auras.HasAura(WintersEmbrace, ctx.CurrentTime))
        {
            var mods = WintersEmbrace.Modifiers;
            for (int i = 0; i < mods.Count; i++)
            {
                if (mods[i].Type == StatType.DamageScale && mods[i].Op == ModifierOp.MultiplyCompound) scale /= mods[i].Value;
            }
        }
        return scale;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Rime;
        TriggerCooldown(ctx);

        _activeDebuffs++;
        hero.Auras.Apply(WintersEmbrace, ctx.CurrentTime);
        if (target != null)
        {
            target.Auras.Apply(_debuff, ctx.CurrentTime);
            hero.TriggerHarmfulEffectApplied(ctx, target);
        }

        PeriodicEffect? debuff = null;
        Action<SimulationContext, EnemyTarget>? demise = null;
        if (target != null)
        {
            demise = (c, enemy) =>
            {
                if (enemy == target && debuff is { IsActive: true }) debuff.Stop(c);
            };
            ctx.EnemyDemising += demise;
        }
        debuff = PeriodicEffect.BeginHasted(ctx, hero, Name, Duration, Constants.AoePulsePeriod, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) =>
            {
                DealPulse(c, target, fraction);
                if (debuff?.PeriodTimer is { IsActive: true } timer) hero.QueueFlushingTick = (DamageLogId, timer);
            },
            onEnd: (c, _) =>
            {
                if (demise != null) c.EnemyDemising -= demise;
                if (--_activeDebuffs == 0) hero.Auras.Remove(WintersEmbrace, c.CurrentTime);
            },
            damageLogId: DamageLogId, damageOverTime: true);
    }

    public void ResetState() => _activeDebuffs = 0;
}
