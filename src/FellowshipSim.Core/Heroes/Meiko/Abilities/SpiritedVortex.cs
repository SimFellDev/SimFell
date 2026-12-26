namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class SpiritedVortex : MeikoFinisher
{
    public const int BuffEffectId = 1570;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Spirited Vortex", BuffEffectId, t.Of<Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.DodgeChance, t.Of<Tuning>().DodgeChanceIncrease)));

    public const int EnfeebledEffectId = 2487;

    public static readonly AuraDef Enfeebled = AuraDef.Tuned(t => AuraDef.Effect("Enfeebled", EnfeebledEffectId, t.Of<Tuning>().EnfeebleDuration,
        modifiers: StatModifier.More(StatType.DamageScale, t.Of<Tuning>().EnfeebleTargetDamageScaleMultiplier)));

    public static readonly AuraDef EnhancedDodge = AuraDef.Tuned(t => AuraDef.Internal("Spirited Vortex: Enhanced Dodge", t.Of<Tuning>().AbilityDuration));

    public const double FirstHitSeconds = 0.5;

    public bool IsHeldAt(SimTime time) =>
        Meiko.HasCombo(First, Second) || _castAt is { } cast && time >= cast && time <= cast + SimTime.FromSeconds(Tuned.FirstHitSeconds);

    public void Reset() => _castAt = null;

    public double NextDodgeScale { get; set; } = 1.0;

    private PeriodicEffect? _vortex;
    private SimTime _vortexStart;
    private SimTime? _castAt;
    private double _vortexMultiplier = 1.0;
    private readonly AuraDef _enhancedDodge;

    public SpiritedVortex(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Palm, Technique.Fist)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AgilityCoefficient;
        AoeTargetThreshold = tuned.TargetCountDamageScalingThreshold;
        _enhancedDodge = Tunings.Aura(EnhancedDodge);
        Hit += Enfeeble;
    }

    private AuraDef EnhancedDodgeAt(double scale) =>
        _enhancedDodge.WithModifiers(StatModifier.Add(StatType.DodgeChance, Tuned.DodgeChanceIncrease * (scale - 1.0)));

    private static void Enfeeble(in DamageContext hit) => hit.Target?.Auras.Apply(Enfeebled, hit.Timestamp);

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        _castAt = ctx.CurrentTime;
        Activate(ctx, target, CastDamageMultiplier);
    }

    public void Activate(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0)
    {
        if (_vortex is { IsActive: true } && _vortexStart <= ctx.CurrentTime) _vortex.Stop(ctx);
        _vortexMultiplier = damageMultiplier;
        _vortexStart = ctx.CurrentTime;
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
        if (NextDodgeScale != 1.0) Owner.Auras.Apply(EnhancedDodgeAt(NextDodgeScale), ctx.CurrentTime);
        else Owner.Auras.Remove(EnhancedDodge, ctx.CurrentTime);
        NextDodgeScale = 1.0;
        _vortex = PeriodicEffect.BeginHasted(ctx, Owner, Name, Tuned.AbilityDuration, Tuned.AbilityPeriod, tickOnStart: true, partialFinalTick: false,
            onTick: (c, _) => DealAoeDamage(c, c.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : c.ActiveEnemies, _vortexMultiplier),
            damageLogId: DamageLogId);
    }
}
