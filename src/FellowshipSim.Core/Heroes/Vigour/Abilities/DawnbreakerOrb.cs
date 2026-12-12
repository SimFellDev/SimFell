namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class DawnbreakerOrb : VigourAbility
{
    public const double HealScaleMin = 0.5, HealScaleMax = 2.0;

    public const double DamageFactorDivider = 1500, DamageScaleMin = 0.5, DamageScaleMax = 2.5;

    public const double TouchSeconds = 0.1;

    public double LifetimeSeconds => Constants.OrbLifetime + (ReturnPass ? ReturnSeconds : 0.0);

    public const double ReturnSeconds = 2.25;

    public const double ReturnStartSeconds = 4.25;

    public const double HealsPerCast = 6.327;

    public const double OutwardSeconds = 2.75;

    public const double OutwardHitsPerEnemy = 0.885, TurnHitsPerEnemy = 0.087, ReturnHitsPerEnemy = 0.699;

    public static readonly ProcKey OrbHitProcKey = ProcKey.Of("dawnbreaker_orb_hit");

    public bool ReturnPass { get; set; }

    public List<Func<SimulationContext, double>> PowerMultipliers { get; } = new();

    public event Action<SimulationContext, HealingDone, PartyMember>? Healed;

    public event Action<SimulationContext>? Conjured;

    private SimTime _activeUntil = SimTime.Zero;
    private SimulationContext? _fight;

    public DawnbreakerOrb(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
    }

    public override double RuneCostNow(SimulationContext ctx) => Constants.ResourceCost;

    public void ResetState()
    {
        _fight = null;
        _activeUntil = SimTime.Zero;
    }

    public bool IsActive(SimTime now) => _fight != null && now < _activeUntil;

    public static double HealScale(PartyMember member) =>
        Math.Clamp(member.Record.StaminaToMaxHealthMultiplier / Vigour.HeroStaminaToMaxHealthMultiplier, HealScaleMin, HealScaleMax);

    public static double DamageScale(EnemyTarget enemy) =>
        Math.Clamp(enemy.MaxHealth / (Math.Max(enemy.Difficulty?.Health ?? 1.0, 1.0) * Vigour.HeroStaminaToMaxHealthMultiplier * DamageFactorDivider),
            DamageScaleMin, DamageScaleMax);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        _fight = ctx;
        TriggerCooldown(ctx);
        var lifetime = LifetimeSeconds;
        _activeUntil = ctx.CurrentTime + SimTime.FromSeconds(lifetime);
        Vigour.SpendRunes(Constants.ResourceCost, ctx);
        var power = (Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime) ? RunicProliferation.RuneAbilityEnhancement : 1.0)
            * Vigour.TakeCastPower(ctx, this);
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        var touches = (int)Math.Round(lifetime / TouchSeconds);
        var touchesWithReturn = (Constants.OrbLifetime + ReturnSeconds) / TouchSeconds;
        var healsPerTouch = HealsPerCast / touchesWithReturn;
        Conjured?.Invoke(ctx);
        Touch(ctx, power, healsPerTouch, HitChance(0.0), runes: true);
        for (var i = 1; i < touches; i++)
        {
            var seconds = i * TouchSeconds;
            var runes = !ReturnPass || seconds < ReturnStartSeconds;
            ctx.Schedule(SimTime.FromSeconds(seconds), c => Touch(c, power, healsPerTouch, HitChance(seconds), runes), AbilityName);
        }
    }

    public double HitChance(double seconds) =>
        seconds < OutwardSeconds ? OutwardHitsPerEnemy * TouchSeconds / OutwardSeconds
        : !ReturnPass || seconds < ReturnStartSeconds ? TurnHitsPerEnemy * TouchSeconds / (ReturnStartSeconds - OutwardSeconds)
        : ReturnHitsPerEnemy * TouchSeconds / (Constants.OrbLifetime + ReturnSeconds - ReturnStartSeconds);

    private void Touch(SimulationContext ctx, double power, double healsPerTouch, double hitChance, bool runes)
    {
        var gain = runes ? Constants.ResourceFractionGainPerHit : 0.0;
        var members = AreaMembers(ctx, healsPerTouch);
        for (var i = 0; i < members.Count; i++)
        {
            var member = members[i];
            var done = Heal(ctx, member, Constants.HealIntellectCoefficient * HealScale(member) * power);
            Healed?.Invoke(ctx, done, member);
            Vigour.GainRunes(gain, ctx);
        }
        var enemies = ctx.ActiveEnemies;
        for (var i = 0; i < enemies.Count; i++)
        {
            if (!ctx.Outcomes.RollProc(OrbHitProcKey, hitChance, ctx) || i >= enemies.Count) continue;
            var enemy = ctx.Outcomes.ChooseTarget(DamageLogId, enemies, ctx, preferred: enemies[i]);
            if (enemy == null || enemy.IsSleeping) continue;
            DealDamage(ctx, enemy, DamageScale(enemy) * power);
            Vigour.GainRunes(gain, ctx);
        }
    }
}
