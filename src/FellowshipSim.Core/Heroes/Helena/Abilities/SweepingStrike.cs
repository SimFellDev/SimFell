namespace FellowshipSim.Core.Heroes.Helena.Abilities;

/// <summary>
/// Ability 981: "Deals 375.6% of Strength physical damage to your target and other nearby enemies and grants you Blood
/// Rally for 6 seconds, healing you for 5% of your maximum Health every second. Enemies hit by Sweeping Strike bleed for
/// 60% of Strength physical damage every 1.5 seconds for 12 seconds." Cooldown 30s; the hits lose damage as sqrt(1/N)
/// beyond one enemy (effect 1274). Blood Rally is effect 3098 and the bleed <see cref="SweepingStrikeBleed"/>.
/// </summary>
public partial class SweepingStrike : HelenaAbility
{
    public const double Coefficient = 3.756;
    public const int BloodRallyEffectId = 3098;
    public const double BloodRallySeconds = 6.0;

    /// <summary>Blood Rally on Helena (effect 3098).</summary>
    public static readonly AuraDef BloodRally = AuraDef.Effect("Sweeping Strike: Blood Rally", BloodRallyEffectId, BloodRallySeconds);

    /// <summary>Blood Rally as it is applied (Lingering Rush lengthens it).</summary>
    public AuraDef BloodRallyBuff { get; set; } = BloodRally;

    /// <summary>
    /// Blood Rally's heal each second, a share of Helena's max health (tuning <c>HealthRegen.PercentOfMaxHealth</c> 0.05 and
    /// <c>HealthRegen.Period</c> 1 of ability 981; Lingering Rush sets its own). Combat logs: 3,505 heals of effect 3098 from
    /// 587 Sweeping Strike casts over the 19 Helena slices, 5.97 a cast, so the period is not hasted and no tick comes at the
    /// application.
    /// </summary>
    public double BloodRallyHealShare { get; set; } = Constants.HealthRegenPercentOfMaxHealth;

    private Heal? _bloodRallyHeal;
    private PeriodicEffect? _bloodRallyTicks;

    private SweepingStrikeBleed? _bleed;

    public SweepingStrike(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = Constants.DamageDamageScalingTargetCountThreshold;
    }

    public override void Connect()
    {
        _bleed = Helena.GetAbility<SweepingStrikeBleed>();
        // Each fight starts with no heals of the fight before.
        Helena.FightBegun += _ => _bloodRallyTicks = null;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var targets = ctx.Outcomes.SelectTargets(DamageLogId, Enemies(ctx, target), ctx);
        double falloff = targets.Count > Constants.DamageDamageScalingTargetCountThreshold
            ? Math.Sqrt((double)Constants.DamageDamageScalingTargetCountThreshold / targets.Count)
            : 1.0;
        for (int i = 0; i < targets.Count; i++)
        {
            DealDamage(ctx, targets[i], damageMultiplier: falloff);
            _bleed?.ApplyTo(ctx, targets[i]);
        }
        Helena.Auras.Apply(BloodRallyBuff, ctx.CurrentTime);
        BeginBloodRally(ctx);
    }

    /// <summary>Blood Rally's heals: <see cref="BloodRallyHealShare"/> of max health each second of the buff, a new cast replacing them.</summary>
    private void BeginBloodRally(SimulationContext ctx)
    {
        if (_bloodRallyTicks is { IsActive: true }) _bloodRallyTicks.Stop(ctx);
        var heal = _bloodRallyHeal ??= new Heal(Helena);
        _bloodRallyTicks = PeriodicEffect.Begin(ctx, BloodRally.Name, BloodRallyBuff.Duration.TotalSeconds, Constants.HealthRegenPeriod,
            tickOnStart: false, partialFinalTick: false, onTick: (c, _) => heal.HealHealthShare(c, c.HeroMember, BloodRallyHealShare));
    }

    /// <summary>Blood Rally's heal: effect 3098's log ID and name.</summary>
    private sealed class Heal(Helena owner) : Ability(owner, LogIds.Effect(BloodRallyEffectId), BloodRally.Name)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
