namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

/// <summary>
/// Ability 992: "Conjure an orb of light that slowly travels forward, healing all allies it touches for (722.5% of Intellect)
/// and damaging enemies for (532.8% of Intellect). The power of Dawnbreaker Orb's damage and healing is affected by the
/// target's maximum health. The higher maximum health the target has, the more damage or healing it does. Each ally and enemy
/// touched by Dawnbreaker Orb generates 8% of a Radiant Rune." Instant, cooldown 10 s, 2 Radiant Runes.
/// </summary>
/// <remarks>
/// The sim has no positions, so the orb's touches come at a rate from the logs: every <see cref="TouchSeconds"/> while it is
/// out, a draw of <see cref="HealsPerTouch"/> members (<see cref="IOutcomeSource.SelectMembers"/>: the log's members in an
/// exact replay) and hits on enemies, each a roll of <see cref="OrbHitProcKey"/> while the rolls succeed (the log's hits in an
/// exact replay).
/// </remarks>
public partial class DawnbreakerOrb : VigourAbility
{
    /// <summary>
    /// The heal's scale (effect 1310, <c>GMMC_Vigor_SkillshotAoeProjectile_HealScaling</c>): the member's hero record's
    /// StaminaToMaxHealthMultiplier over Vigour's, from 0.5 to 2 (rows <c>OutputScaling.Healing.ResultMin</c> and
    /// <c>ResultMax</c>; game-data-authority, build 26320967).
    /// </summary>
    public const double HealScaleMin = 0.5, HealScaleMax = 2.0;

    /// <summary>
    /// The damage's scale (effect 1311, <c>GMMC_Vigor_SkillshotAoeProjectile_DamageScaling</c>): the enemy's max health over
    /// max(its difficulty's health scale, 1) × Vigour's StaminaToMaxHealthMultiplier × 1500, from 0.5 to 2.5 (rows
    /// <c>OutputScaling.Damage.FactorDivider</c>, <c>ResultMin</c> and <c>ResultMax</c>).
    /// </summary>
    public const double DamageFactorDivider = 1500, DamageScaleMin = 0.5, DamageScaleMax = 2.5;

    /// <summary>Seconds between two touches: the replay's <c>HealMatchSeconds</c> of 0.1 meets each log heal.</summary>
    public const double TouchSeconds = 0.1;

    /// <summary>
    /// Seconds the orb is out without Light's Reverence: tuning <c>Orb.Lifetime</c> (<see cref="Constants.OrbLifetime"/>).
    /// With Light's Reverence it turns back (<see cref="ReturnSeconds"/>).
    /// </summary>
    public double LifetimeSeconds => Constants.OrbLifetime + (ReturnPass ? ReturnSeconds : 0.0);

    /// <summary>
    /// Seconds Light's Reverence's return adds to <see cref="Constants.OrbLifetime"/>. Combat logs, the orb's heals and hits by
    /// their seconds after the cast over the 3,038 casts of the 24 Vigour slices of the patch, each Vigour with the legendary
    /// (<c>data/research/tank-healer/wp15-vigour/orb-offsets.txt</c>): the outward pass to 2.75 s, few from 2.75 to 4.25 s, the
    /// return from 4.25 s (2.75 s and <c>PingPong.AtPivotWaitTime</c> 1.5), and 5 heals and 4 hits a quarter second from 7.25 s.
    /// </summary>
    public const double ReturnSeconds = 2.25;

    /// <summary>Seconds after the cast the return starts (above): its touches generate no rune (game-data-authority: the <c>ReturnTraveling</c> test).</summary>
    public const double ReturnStartSeconds = 4.25;

    /// <summary>
    /// The heals of a cast: combat logs, 19,221 heals over the 3,038 casts of the 24 Vigour slices of the patch (6.327 a cast;
    /// at most 4 members a cast, a member up to 3 times).
    /// </summary>
    public const double HealsPerCast = 6.327;

    /// <summary>The hits of a cast: combat logs, 38,752 hits over the 3,038 casts of the 24 Vigour slices of the patch.</summary>
    public const double HitsPerCast = 12.756;

    public const string OrbHitProcKey = "dawnbreaker_orb_hit";

    /// <summary>Light's Reverence: the orb returns, ×1.25 healing and damage.</summary>
    public bool ReturnPass { get; set; }

    /// <summary>Multipliers on the orb's heal and damage (Light's Reverence).</summary>
    public List<Func<SimulationContext, double>> PowerMultipliers { get; } = new();

    /// <summary>Raised for each heal of the orb, with the heal and its member (Meticulous Runesmith).</summary>
    public event Action<SimulationContext, HealingDone, PartyMember>? Healed;

    /// <summary>Raised as a cast resolves (Dawn Strider).</summary>
    public event Action<SimulationContext>? Conjured;

    private SimTime _activeUntil = SimTime.Zero;
    private SimulationContext? _fight;

    public DawnbreakerOrb(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        // The record's cooldownDurationScalesOff lists Haste: the cooldown is divided by Haste as it starts (GE_Shared_Cooldown_HasteScale).
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
    }

    public override double RuneCostNow(SimulationContext ctx) => Constants.ResourceCost;

    public void ResetState()
    {
        _fight = null;
        _activeUntil = SimTime.Zero;
    }

    /// <summary>The orb is out (Dawn Strider: "When you cast Dawnbreaker Orb, and while it is active").</summary>
    public bool IsActive(SimTime now) => _fight != null && now < _activeUntil;

    /// <summary>The heal scale of the orb on <paramref name="member"/>.</summary>
    public static double HealScale(PartyMember member) =>
        Math.Clamp(member.Record.StaminaToMaxHealthMultiplier / Vigour.HeroStaminaToMaxHealthMultiplier, HealScaleMin, HealScaleMax);

    /// <summary>The damage scale of the orb on <paramref name="enemy"/>.</summary>
    public static double DamageScale(EnemyTarget enemy) =>
        Math.Clamp(enemy.MaxHealth / (Math.Max(enemy.Difficulty?.Health ?? 1.0, 1.0) * Vigour.HeroStaminaToMaxHealthMultiplier * DamageFactorDivider),
            DamageScaleMin, DamageScaleMax);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        _fight = ctx;
        TriggerCooldown(ctx);
        double lifetime = LifetimeSeconds;
        // The orb is out as its runes are spent (Dawn Strider: "When you cast Dawnbreaker Orb").
        _activeUntil = ctx.CurrentTime + SimTime.FromSeconds(lifetime);
        Vigour.SpendRunes(Constants.ResourceCost, ctx);
        // The cast's power: Runic Proliferation and the multipliers, as the orb is conjured.
        double power = (Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime) ? RunicProliferation.RuneAbilityEnhancement : 1.0)
            * Vigour.TakeCastPower(ctx, this);
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        int touches = (int)Math.Round(lifetime / TouchSeconds);
        // The rates by touch of a lifetime with the return: a shorter lifetime has fewer touches at the same rate.
        double touchesWithReturn = (Constants.OrbLifetime + ReturnSeconds) / TouchSeconds;
        double healsPerTouch = HealsPerCast / touchesWithReturn;
        double hitsPerTouch = HitsPerCast / touchesWithReturn;
        double hitChance = hitsPerTouch / (1.0 + hitsPerTouch);
        Conjured?.Invoke(ctx);
        Touch(ctx, power, healsPerTouch, hitChance, runes: true);
        for (int i = 1; i < touches; i++)
        {
            bool runes = !ReturnPass || i * TouchSeconds < ReturnStartSeconds;
            ctx.Schedule(SimTime.FromSeconds(i * TouchSeconds), c => Touch(c, power, healsPerTouch, hitChance, runes), AbilityName);
        }
    }

    /// <summary>One touch: the members drawn are healed, and each successful roll hits an enemy; <paramref name="runes"/> on the outward pass.</summary>
    private void Touch(SimulationContext ctx, double power, double healsPerTouch, double hitChance, bool runes)
    {
        double gain = runes ? Constants.ResourceFractionGainPerHit : 0.0;
        var members = AreaMembers(ctx, healsPerTouch);
        for (int i = 0; i < members.Count; i++)
        {
            var member = members[i];
            var done = Heal(ctx, member, Constants.HealIntellectCoefficient * HealScale(member) * power);
            Healed?.Invoke(ctx, done, member);
            Vigour.GainRunes(gain, ctx);
        }
        if (ctx.ActiveEnemies.Count == 0) return;
        for (int hits = 0; hits < ctx.ActiveEnemies.Count && ctx.Outcomes.RollProc(OrbHitProcKey, hitChance, ctx); hits++)
        {
            // An enemy drawn on the fight's dice; an exact replay takes the log's enemy hit now, or the drawn one's on a tie.
            var enemies = ctx.ActiveEnemies;
            var drawn = enemies[Math.Min(enemies.Count - 1, (int)(ctx.Rng.NextDouble() * enemies.Count))];
            var enemy = ctx.Outcomes.ChooseTarget(DamageLogId, enemies, ctx, preferred: drawn);
            if (enemy == null || enemy.IsSleeping) break;
            DealDamage(ctx, enemy, DamageScale(enemy) * power);
            Vigour.GainRunes(gain, ctx);
        }
    }
}
