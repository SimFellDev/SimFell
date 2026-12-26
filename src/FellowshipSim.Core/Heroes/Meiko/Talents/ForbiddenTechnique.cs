using FellowshipSim.Core.Customization.WeaponAbilities;
using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class ForbiddenTechnique : Talent
{
    private static readonly TallyName TalentTallyName = TallyName.Of(TalentName);

    public const int DebuffEffectId = 1508;
    public const int EruptionEffectId = 1509;
    public const int ReductionEffectId = 3140;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, DebuffEffectId,
        t.Of<Tuning>().DamageBuilderDuration, t.Of<Tuning>().DamageBuilderMaxStackCount) with { ReapplyKeepsExpiry = true });

    public static readonly AuraDef Reduction = AuraDef.Tuned(t => AuraDef.Effect("Forbidden Technique: Damage Reduction", ReductionEffectId,
        t.Of<Tuning>().MeleeDamageImmediateSelfBuffTalentDamageBuilderDamageReductionDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    private AuraDef TunedReduction => field ??= Tunings.Aura(Reduction);

    private EnemyTarget? _marked;
    private double _accumulated;
    private bool _erupting;
    private int _reductionStacks;
    private SimTime _markEnds;
    private PeriodicEffect? _eruptions;
    private SimulationContext? _fight;
    private SimTime _lastSeen;

    private void Follow(SimulationContext ctx)
    {
        if (_fight != ctx || ctx.CurrentTime < _lastSeen)
        {
            _marked = null;
            _accumulated = 0.0;
            _eruptions = null;
            _erupting = false;
            _fight = ctx;
        }
        _lastSeen = ctx.CurrentTime;
    }

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<DoublePalmStrike>() is not { } doublePalm) return;
        var eruptionId = LogIds.Effect(EruptionEffectId);
        var vortex = hero.GetAbility<SpiritedVortex>();
        doublePalm.Striking += (ctx, target) => Mark(ctx, hero, target, eruptionId);
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.SimContext is not { } ctx) return;
            Follow(ctx);
            if (hit.Target == null || hit.Target != _marked) return;
            if (!_erupting && Accumulates(hit, hero, vortex, eruptionId)) _accumulated += hit.Amount * Tuned.MeleeDamageImmediateSelfBuffTalentDamageBuilderDamageDealtMultiplier;
            if (hit.AbilityId == EarthfistBarrage.AbilityId) hit.Target.Auras.Apply(Debuff, ctx.CurrentTime);
        };
        hero.OnEnemyDefeated += (ctx, enemy) =>
        {
            Follow(ctx);
            if (enemy != _marked) return;
            End(ctx, hero, enemy, eruptionId);
            _eruptions?.Stop(ctx);
        };
    }

    private static bool Accumulates(in DamageContext hit, Hero hero, SpiritedVortex? vortex, int eruptionId)
    {
        if (hit.AbilityId == eruptionId || hit.AbilityId == hero.WeaponAbility?.DamageLogId) return false;
        if (hit.AbilityId == LogIds.Effect(AlzeracsShackle.FreezeEffectId) || hit.AbilityId == LogIds.Effect(AlzeracsShackle.SlowEffectId)) return false;
        return hit.AbilityId != vortex?.DamageLogId || vortex.IsHeldAt(hit.Timestamp);
    }

    private void Mark(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        Follow(ctx);
        if (_marked != null) End(ctx, hero, _marked, eruptionId);
        _eruptions?.Stop(ctx);
        _marked?.Auras.Remove(Debuff, ctx.CurrentTime);
        _marked = target;
        _accumulated = 0.0;
        _reductionStacks = 1;
        target.Auras.Apply(Debuff, ctx.CurrentTime);
        _markEnds = ctx.CurrentTime + SimTime.FromSeconds(Tuned.DamageBuilderDuration);
        _eruptions = PeriodicEffect.Begin(ctx, TalentName, Tuned.DamageBuilderDuration, Tuned.MeleeDamageImmediateSelfBuffTalentDamageBuilderPeriod, tickOnStart: false, partialFinalTick: false,
            onTick: (c, _) =>
            {
                if (c.CurrentTime >= _markEnds) End(c, hero, target, eruptionId);
                else Tick(c, hero, target, eruptionId);
            },
            onEnd: (c, _) =>
            {
                if (_marked != target) return;
                target.Auras.Remove(Debuff, c.CurrentTime);
                _marked = null;
            });
    }

    private void Tick(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        Erupt(ctx, hero, target, eruptionId);
        var now = ctx.CurrentTime;
        var stacks = target.Auras.GetStacks(Debuff, now);
        if (stacks < 1) return;
        _reductionStacks = Math.Max(_reductionStacks, stacks);
        Reduce(ctx, hero);
        target.Auras.Apply(Debuff, now, setStacks: 1);
    }

    private void End(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        Erupt(ctx, hero, target, eruptionId);
        Reduce(ctx, hero);
    }

    private void Reduce(SimulationContext ctx, Hero hero)
    {
        var now = ctx.CurrentTime;
        if (hero.Auras.Get(Reduction, now) is { } current)
        {
            hero.Auras.Apply(current.Def, now);
            return;
        }
        var reduction = Tuned.MeleeDamageImmediateSelfBuffTalentDamageBuilderDamageReductionPerStack * _reductionStacks;
        hero.Auras.Apply(TunedReduction.WithModifiers(StatModifier.Add(StatType.PhysicalDamageReduction, reduction),
            StatModifier.Add(StatType.MagicDamageReduction, reduction)), now);
    }

    private void Erupt(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        var amount = _accumulated;
        _accumulated = 0.0;
        if (amount <= 0) return;
        var nearby = ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(eruptionId, nearby, ctx);
        var others = struck.Count(enemy => enemy != target);
        double threshold = Tuned.MeleeDamageImmediateSelfBuffTalentDamageBuilderTargetCountThreshold;
        var falloff = others > threshold ? Math.Sqrt(threshold / others) : 1.0;
        _erupting = true;
        for (var i = 0; i < struck.Count; i++)
        {
            ctx.ApplyDamage(hero, struck[i], amount * falloff, eruptionId, TalentTallyName, canCrit: false, 0.0, 1.0);
        }
        _erupting = false;
    }
}
