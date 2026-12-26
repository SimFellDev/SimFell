namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class DawnbreakerOrb : VigourAbility
{
    public const double HealScaleMin = 0.5, HealScaleMax = 2.0;

    public const double DamageFactorDivider = 1500, DamageScaleMin = 0.5, DamageScaleMax = 2.5;

    public const double TouchSeconds = 0.1;

    public double LifetimeSeconds => Tuned.OrbLifetime + (ReturnPass ? Tuned.ReturnSeconds : 0.0);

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
        BaseCoefficient = Tunings.Of<Tuning>().DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
    }

    public override double RuneCostNow(SimulationContext ctx) => Tuned.ResourceCost;

    public void ResetState()
    {
        _fight = null;
        _activeUntil = SimTime.Zero;
    }

    public bool IsActive(SimTime now) => _fight != null && now < _activeUntil;

    public double HealScale(PartyMember member)
    {
        var scale = member.IsHero ? 1.0 : member.Record.StaminaToMaxHealthMultiplier / Vigour.Tuned.HeroStaminaToMaxHealthMultiplier;
        return Math.Min(Math.Max(scale, Tuned.HealScaleMin), Tuned.HealScaleMax);
    }

    public double DamageScale(EnemyTarget enemy)
    {
        var scale = enemy.MaxHealth / (Math.Max(enemy.Difficulty?.Health ?? 1.0, 1.0) * Vigour.Tuned.HeroStaminaToMaxHealthMultiplier * Tuned.DamageFactorDivider);
        return Math.Min(Math.Max(scale, Tuned.DamageScaleMin), Tuned.DamageScaleMax);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        _fight = ctx;
        TriggerCooldown(ctx);
        var lifetime = LifetimeSeconds;
        _activeUntil = ctx.CurrentTime + SimTime.FromSeconds(lifetime);
        Vigour.SpendRunes(Tuned.ResourceCost, ctx);
        var power = (Vigour.Auras.HasAura(RunicProliferation.Buff, ctx.CurrentTime) ? Tuned.InstantResourceGainBuffRuneAbilityEnhancementMultiplier : 1.0)
            * Vigour.TakeCastPower(ctx, this);
        foreach (var multiplier in PowerMultipliers) power *= multiplier(ctx);
        var touches = (int)Math.Round(lifetime / Tuned.TouchSeconds);
        var touchesWithReturn = (Tuned.OrbLifetime + Tuned.ReturnSeconds) / Tuned.TouchSeconds;
        var healsPerTouch = Tuned.HealsPerCast / touchesWithReturn;
        Conjured?.Invoke(ctx);
        Touch(ctx, power, healsPerTouch, HitChance(0.0), runes: true);
        for (var i = 1; i < touches; i++)
        {
            var seconds = i * Tuned.TouchSeconds;
            var runes = !ReturnPass || seconds < Tuned.ReturnStartSeconds;
            ctx.Schedule(SimTime.FromSeconds(seconds), c => Touch(c, power, healsPerTouch, HitChance(seconds), runes), AbilityName);
        }
    }

    public double HitChance(double seconds) =>
        seconds < Tuned.OutwardSeconds ? Tuned.OutwardHitsPerEnemy * Tuned.TouchSeconds / Tuned.OutwardSeconds
        : !ReturnPass || seconds < Tuned.ReturnStartSeconds ? Tuned.TurnHitsPerEnemy * Tuned.TouchSeconds / (Tuned.ReturnStartSeconds - Tuned.OutwardSeconds)
        : Tuned.ReturnHitsPerEnemy * Tuned.TouchSeconds / (Tuned.OrbLifetime + Tuned.ReturnSeconds - Tuned.ReturnStartSeconds);

    private void Touch(SimulationContext ctx, double power, double healsPerTouch, double hitChance, bool runes)
    {
        var gain = runes ? Tuned.ResourceFractionGainPerHit : 0.0;
        var members = AreaMembers(ctx, healsPerTouch);
        for (var i = 0; i < members.Count; i++)
        {
            var member = members[i];
            var done = Heal(ctx, member, Tuned.HealIntellectCoefficient * HealScale(member) * power);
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
