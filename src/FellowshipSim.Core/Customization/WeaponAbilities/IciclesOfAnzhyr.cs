namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class IciclesOfAnzhyr : Ability
{
    public const double Coefficient = 1.44;
    public const double FirstWaveSeconds = 0.27;
    public const double TargetThreshold = 15;
    public const double CursedDamageMultiplier = 3.0;

    public const int CurseEffectId = 2286;
    public const string CurseName = "Curse of An'zhyr";
    private static readonly TallyName CurseTallyName = TallyName.Of(CurseName);
    public const double CurseCoefficient = 0.384;

    public static readonly AuraDef Curse = AuraDef.Effect(CurseName, CurseEffectId);

    private readonly CurseTick _curse;

    public IciclesOfAnzhyr(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Coefficient;
        AoeTargetThreshold = Tunings.Of<Tuning>().TargetThreshold;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        _curse = new CurseTick(owner);
        owner.DotDamageIds.Add(LogIds.Effect(CurseEffectId));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (_fight != ctx)
        {
            _fight = ctx;
            _curses.Clear();
        }
        var now = ctx.CurrentTime;
        var damage = BaseDamage(ctx, null);
        var critChance = Owner.CritChance(now) + CritChanceBonus;
        var critMultiplier = CritMultiplierAt(now);
        var curse = new CurseSnapshot(_curse.BaseDamage(ctx, null), critChance, critMultiplier);
        for (var i = 0; i < Tuned.AoeNumberOfVolleys; i++)
        {
            var final = i == Tuned.AoeNumberOfVolleys - 1;
            ctx.Schedule(SimTime.FromSeconds(Tuned.FirstWaveSeconds + i * Tuned.AoeVolleyInterval),
                c => Wave(c, target, final, damage, critChance, critMultiplier, curse), Name);
        }
    }

    private sealed record CurseSnapshot(double Damage, double CritChance, double CritMultiplier);

    private readonly Dictionary<EnemyTarget, CurseSnapshot> _curses = new();
    private SimulationContext? _fight;

    private void Wave(SimulationContext ctx, EnemyTarget target, bool final, double damage, double critChance, double critMultiplier, CurseSnapshot curse)
    {
        var enemies = ctx.ActiveEnemies.Count == 0 && target is { IsSleeping: false } ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        var falloff = struck.Count > Tuned.TargetThreshold ? Math.Sqrt(Tuned.TargetThreshold / struck.Count) : 1.0;
        foreach (var enemy in struck)
        {
            var cursed = enemy.Auras.HasAura(Curse, ctx.CurrentTime);
            var multiplier = falloff * (cursed ? Tuned.CursedDamageMultiplier : 1.0);
            var now = ctx.CurrentTime;
            ctx.ApplyDamage(Owner, enemy, damage * multiplier * Owner.DamageMultiplierAgainst(enemy, now), DamageLogId, TallyName, canCrit: true,
                critChance + Owner.CritChanceAgainst(enemy, now) - Owner.CritChance(now), critMultiplier, snapshot: true);
            if (final)
            {
                var ticking = _curses.ContainsKey(enemy) && cursed;
                _curses[enemy] = curse;
                if (!ticking) Afflict(ctx, enemy);
            }
        }
    }

    private void Afflict(SimulationContext ctx, EnemyTarget enemy)
    {
        enemy.Auras.Apply(Curse, ctx.CurrentTime);
        HastedTimer? timer = null;
        void Tick(SimulationContext tickContext)
        {
            if (enemy.IsSleeping || !_curses.TryGetValue(enemy, out var snap))
            {
                timer!.Cancel();
                return;
            }
            var now = tickContext.CurrentTime;
            tickContext.ApplyDamage(Owner, enemy, snap.Damage * Owner.DamageMultiplierAgainst(enemy, now), _curse.DamageLogId, CurseTallyName, canCrit: true,
                snap.CritChance + Owner.CritChanceAgainst(enemy, now) - Owner.CritChance(now), snap.CritMultiplier, snapshot: true);
        }
        timer = HastedTimer.StartPeriod(ctx, Owner, Tuned.DebuffTickInterval, Tick, CurseName, _curse.DamageLogId);
    }

    private sealed class CurseTick : Ability
    {
        public CurseTick(Hero owner) : base(owner, LogIds.Effect(CurseEffectId), CurseName, AbilityCategory)
        {
            BaseCoefficient = Tunings.Of<Tuning>().CurseCoefficient;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
