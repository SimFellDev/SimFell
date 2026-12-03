namespace FellowshipSim.Core.Customization.WeaponAbilities;

public partial class AlzeracsShackle : Ability
{
    public const double Coefficient = 0.63;
    public const double TargetThreshold = 8;
    public const double FreezeLandSeconds = 0.168;

    public const int FreezeEffectId = 63;
    public const string FreezeName = "Al'zerac's Shackle: Freeze";
    public const double FreezeCoefficient = 1.74;
    public const double FreezeTickSeconds = 1.5;

    public const int SlowEffectId = 65;
    public const string SlowName = "Al'zerac's Shackle: Slow";
    public const double SlowCoefficient = 0.252;
    public const double SlowSeconds = 15.0;
    public const double SlowTickSeconds = 2.0;

    public static readonly AuraDef Freeze = AuraDef.Effect(FreezeName, FreezeEffectId, Constants.StunDuration);

    public static readonly AuraDef Slow = AuraDef.Effect(SlowName, SlowEffectId, SlowSeconds);

    private readonly Tick _freezeTick;
    private readonly Tick _slowTick;

    private readonly Dictionary<EnemyTarget, PeriodicEffect> _freezes = new();
    private readonly Dictionary<EnemyTarget, PeriodicEffect> _slows = new();
    private SimulationContext? _fight;

    public AlzeracsShackle(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
        AoeTargetThreshold = TargetThreshold;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
        _freezeTick = new Tick(owner, FreezeEffectId, FreezeName, FreezeCoefficient);
        _slowTick = new Tick(owner, SlowEffectId, SlowName, SlowCoefficient);
        owner.DotDamageIds.Add(_freezeTick.DamageLogId);
        owner.DotDamageIds.Add(_slowTick.DamageLogId);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (_fight != ctx)
        {
            _fight = ctx;
            _freezes.Clear();
            _slows.Clear();
        }
        ctx.Schedule(SimTime.FromSeconds(FreezeLandSeconds), c => { if (!target.IsSleeping) Frost(c, target); }, FreezeName);
    }

    private void Frost(SimulationContext ctx, EnemyTarget target)
    {
        if (_freezes.Remove(target, out var old)) old.Stop(ctx);
        target.Auras.Apply(Freeze, ctx.CurrentTime);
        var numbers = _freezeTick.Take(ctx, CritChanceBonus);
        PeriodicEffect? freeze = null;
        freeze = PeriodicEffect.BeginHasted(ctx, Owner, FreezeName, Constants.StunDuration, FreezeTickSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) => _freezeTick.Deal(c, target, numbers, fraction),
            onEnd: (c, clipped) =>
            {
                if (_freezes.GetValueOrDefault(target) == freeze) _freezes.Remove(target);
                target.Auras.Remove(Freeze, c.CurrentTime);
                if (!clipped && !target.IsSleeping) Explode(c, target);
            },
            damageLogId: _freezeTick.DamageLogId, target: target, damageOverTime: true);
        freeze.TicksAfterTargetDies = true;
        _freezes[target] = freeze;
    }

    private void Explode(SimulationContext ctx, EnemyTarget target)
    {
        IReadOnlyList<EnemyTarget> enemies = ctx.ActiveEnemies.Count == 0 && !target.IsSleeping ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        double falloff = struck.Count > TargetThreshold ? Math.Sqrt(TargetThreshold / struck.Count) : 1.0;
        foreach (var enemy in struck)
        {
            DealDamage(ctx, enemy, damageMultiplier: falloff);
            Chill(ctx, enemy);
        }
    }

    private void Chill(SimulationContext ctx, EnemyTarget enemy)
    {
        if (_slows.Remove(enemy, out var old)) old.Stop(ctx);
        enemy.Auras.Apply(Slow, ctx.CurrentTime);
        var numbers = _slowTick.Take(ctx, CritChanceBonus);
        PeriodicEffect? slow = null;
        slow = PeriodicEffect.BeginHasted(ctx, Owner, SlowName, SlowSeconds, SlowTickSeconds, tickOnStart: false, partialFinalTick: true,
            onTick: (c, fraction) => _slowTick.Deal(c, enemy, numbers, fraction),
            onEnd: (c, clipped) =>
            {
                if (_slows.GetValueOrDefault(enemy) != slow) return;
                _slows.Remove(enemy);
                enemy.Auras.Remove(Slow, c.CurrentTime);
            },
            damageLogId: _slowTick.DamageLogId, target: enemy, damageOverTime: true);
        slow.TicksAfterTargetDies = true;
        _slows[enemy] = slow;
    }

    private sealed record Numbers(double Damage, double CritChance, double CritMultiplier);

    private sealed class Tick : Ability
    {
        public Tick(Hero owner, int effectId, string name, double coefficient)
            : base(owner, LogIds.Effect(effectId), name, AbilityCategory)
        {
            BaseCoefficient = coefficient;
        }

        public Numbers Take(SimulationContext ctx, double weaponCritChanceBonus)
        {
            var now = ctx.CurrentTime;
            return new Numbers(BaseDamage(ctx, null), Owner.CritChance(now) + CritChanceBonus + weaponCritChanceBonus, CritMultiplierAt(now));
        }

        public void Deal(SimulationContext ctx, EnemyTarget enemy, Numbers numbers, double fraction)
        {
            var now = ctx.CurrentTime;
            ctx.ApplyDamage(Owner, enemy, numbers.Damage * fraction * Owner.DamageMultiplierAgainst(enemy, now), DamageLogId, Name, canCrit: true,
                numbers.CritChance + Owner.CritChanceAgainst(enemy, now) - Owner.CritChance(now), numbers.CritMultiplier, snapshot: true);
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
