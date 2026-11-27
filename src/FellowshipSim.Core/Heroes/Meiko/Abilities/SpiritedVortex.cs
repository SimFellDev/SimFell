namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1120, a Palm Technique finisher (Spirit Palm then Earth Fist): "Meiko creates a vortex of winds around her,
/// providing +15% Dodge Chance and dealing 105.56% of Agility damage every 2 seconds for 30 seconds to all nearby enemies.
/// Enemies that take damage from Spirited Vortex have 35% reduced Movement Speed and 10% reduced Damage for 5 seconds. Can
/// be used during Global Cooldown". Logged under 1120. Effect 1570 on Meiko marks the vortex's time.
/// </summary>
public partial class SpiritedVortex : MeikoFinisher
{
    /// <summary>Effect 1570: the vortex on Meiko.</summary>
    public const int BuffEffectId = 1570;

    /// <summary>
    /// Effect 1570: DodgeChance + <see cref="Constants.DodgeChanceIncrease"/> (Additive) for the vortex's 30 s (game data:
    /// <c>GE_Meiko_DurationalAoeDamageBuff_BuffIcon</c>, SetByCaller.DodgeChance, row
    /// <c>Meiko.DurationalAoeDamageBuff.DodgeChanceIncrease</c> 0.15).
    /// </summary>
    public static readonly AuraDef Buff = AuraDef.Effect("Spirited Vortex", BuffEffectId, AbilityDuration,
        modifiers: StatModifier.Add(StatType.DodgeChance, Constants.DodgeChanceIncrease));

    /// <summary>Effect 2487: Enfeebled on each enemy a vortex hit struck.</summary>
    public const int EnfeebledEffectId = 2487;

    /// <summary>
    /// Enfeebled: the enemy's DamageScale × <see cref="Constants.EnfeebleTargetDamageScaleMultiplier"/> (MultiplyCompound) for
    /// <see cref="Constants.EnfeebleDuration"/> s, applied again by each vortex hit (game data: tuning
    /// <c>Enfeeble.TargetDamageScaleMultiplier</c> and <c>Enfeeble.Duration</c> of ability 1120, effect 2487). Combat logs
    /// (7Zmfx9gq6HjvThzc fight 2): 107 applications and 3,079 refreshes of 1002487, each 5 s, all from ability 1120.
    /// </summary>
    public static readonly AuraDef Enfeebled = AuraDef.Effect("Enfeebled", EnfeebledEffectId, Constants.EnfeebleDuration,
        modifiers: StatModifier.More(StatType.DamageScale, Constants.EnfeebleTargetDamageScaleMultiplier));

    /// <summary>
    /// The dodge past <see cref="Buff"/>'s of an enhanced vortex: DodgeChance + 0.15 × (scale − 1) for the vortex's 30 s, the
    /// scale <see cref="NextDodgeScale"/> (the vortex actor's SetByCaller.DodgeChance is 0.15 × DodgeChanceScale, game data
    /// <c>Prepare Spawning of Actor</c> 1177 to 1318). The engine's own aura: the log shows the vortex's one effect, 1570.
    /// </summary>
    public static readonly AuraDef EnhancedDodge = AuraDef.Internal("Spirited Vortex: Enhanced Dodge", AbilityDuration, 1,
        StatModifier.Add(StatType.DodgeChance, Constants.DodgeChanceIncrease));

    /// <summary>The next vortex's dodge scale: 1, or 2 for a vortex Warden of the Temple enhances.</summary>
    public double NextDodgeScale { get; set; } = 1.0;

    private PeriodicEffect? _vortex;
    private SimTime _vortexStart;
    private double _vortexMultiplier = 1.0;

    public SpiritedVortex(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Palm, Technique.Fist)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        AoeTargetThreshold = Constants.TargetCountDamageScalingThreshold;
        Hit += Enfeeble;
    }

    /// <summary>
    /// A vortex hit puts <see cref="Enfeebled"/> on its enemy. In a replay the enemies' hits are the log's, so the aura
    /// changes no hit there.
    /// </summary>
    private static void Enfeeble(in DamageContext hit) => hit.Target?.Auras.Apply(Enfeebled, hit.Timestamp);

    protected override void Strike(SimulationContext ctx, EnemyTarget target) => Activate(ctx, target, CastDamageMultiplier);

    /// <summary>
    /// Starts a vortex around Meiko with <paramref name="damageMultiplier"/> on its hits, ending the one before (the
    /// finisher, and Will of Stone's Shatter Earth). <see cref="AbilityPeriod"/> is hasted: combat logs (27 fights) have a hit
    /// on every enemy at the cast, then every 1.17-1.78s with the Haste of the moment.
    /// </summary>
    public void Activate(SimulationContext ctx, EnemyTarget target, double damageMultiplier = 1.0)
    {
        // A vortex of an earlier iteration (its clock past this one's) is gone with that iteration.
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
