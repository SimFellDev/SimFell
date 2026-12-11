namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class SpiritedVortex : MeikoFinisher
{
    public const int BuffEffectId = 1570;

    public static readonly AuraDef Buff = AuraDef.Effect("Spirited Vortex", BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Add(StatType.DodgeChance, Constants.DodgeChanceIncrease));

    public const int EnfeebledEffectId = 2487;

    public static readonly AuraDef Enfeebled = AuraDef.Effect("Enfeebled", EnfeebledEffectId, Constants.EnfeebleDuration,
        modifiers: StatModifier.More(StatType.DamageScale, Constants.EnfeebleTargetDamageScaleMultiplier));

    public static readonly AuraDef EnhancedDodge = AuraDef.Internal("Spirited Vortex: Enhanced Dodge", AbilityDuration, 1,
        StatModifier.Add(StatType.DodgeChance, Constants.DodgeChanceIncrease));

    public const double FirstHitSeconds = 0.5;

    public bool IsHeldAt(SimTime time) =>
        Meiko.HasCombo(First, Second) || _castAt is { } cast && time >= cast && time <= cast + SimTime.FromSeconds(FirstHitSeconds);

    public void Reset() => _castAt = null;

    public double NextDodgeScale { get; set; } = 1.0;

    private PeriodicEffect? _vortex;
    private SimTime _vortexStart;
    private SimTime? _castAt;
    private double _vortexMultiplier = 1.0;

    public SpiritedVortex(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Palm, Technique.Fist)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        AoeTargetThreshold = Constants.TargetCountDamageScalingThreshold;
        Hit += Enfeeble;
    }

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
        if (NextDodgeScale > 1.0) Owner.Auras.Apply(EnhancedDodge, ctx.CurrentTime);
        else Owner.Auras.Remove(EnhancedDodge, ctx.CurrentTime);
        NextDodgeScale = 1.0;
        _vortex = PeriodicEffect.BeginHasted(ctx, Owner, Name, AbilityDuration, AbilityPeriod, tickOnStart: true, partialFinalTick: false,
            onTick: (c, _) => DealAoeDamage(c, c.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : c.ActiveEnemies, _vortexMultiplier),
            damageLogId: DamageLogId);
    }
}
