using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

public partial class ForbiddenTechnique : Talent
{
    public const int DebuffEffectId = 1508;
    public const int EruptionEffectId = 1509;

    public static readonly AuraDef Debuff = AuraDef.Effect(TalentName, DebuffEffectId, Constants.DamageBuilderDuration, Constants.DamageBuilderMaxStackCount);

    public override string Name => TalentName;
    public override int Id => TalentId;

    private EnemyTarget? _marked;
    private double _accumulated;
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
            _fight = ctx;
        }
        _lastSeen = ctx.CurrentTime;
    }

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<DoublePalmStrike>() is not { } doublePalm) return;
        int eruptionId = LogIds.Effect(EruptionEffectId);
        doublePalm.Struck += (ctx, target) => Mark(ctx, hero, target, eruptionId);
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.SimContext is not { } ctx) return;
            Follow(ctx);
            if (hit.Target != null && hit.Target == _marked && hit.AbilityId != eruptionId) _accumulated += hit.Amount * Constants.MeleeDamageImmediateSelfBuffTalentDamageBuilderDamageDealtMultiplier;
        };
        if (hero.GetAbility<EarthfistBarrage>() is { } barrage)
        {
            barrage.Punched += (ctx, target) =>
            {
                if (target == _marked) target.Auras.Apply(Debuff, ctx.CurrentTime);
            };
        }
        hero.OnEnemyDefeated += (ctx, enemy) =>
        {
            Follow(ctx);
            if (enemy != _marked) return;
            Erupt(ctx, hero, enemy, eruptionId);
            _eruptions?.Stop(ctx);
        };
    }

    private void Mark(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        Follow(ctx);
        if (_marked != null) Erupt(ctx, hero, _marked, eruptionId);
        _eruptions?.Stop(ctx);
        _marked?.Auras.Remove(Debuff, ctx.CurrentTime);
        _marked = target;
        _accumulated = 0.0;
        target.Auras.Apply(Debuff, ctx.CurrentTime);
        _eruptions = PeriodicEffect.Begin(ctx, TalentName, Constants.DamageBuilderDuration, Constants.MeleeDamageImmediateSelfBuffTalentDamageBuilderPeriod, tickOnStart: false, partialFinalTick: false,
            onTick: (c, _) => Erupt(c, hero, target, eruptionId),
            onEnd: (c, _) =>
            {
                if (_marked != target) return;
                target.Auras.Remove(Debuff, c.CurrentTime);
                _marked = null;
            });
    }

    private void Erupt(SimulationContext ctx, Hero hero, EnemyTarget target, int eruptionId)
    {
        double amount = _accumulated;
        _accumulated = 0.0;
        if (amount <= 0) return;
        IReadOnlyList<EnemyTarget> nearby = ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies;
        var struck = ctx.Outcomes.SelectTargets(eruptionId, nearby, ctx);
        double falloff = struck.Count > Constants.MeleeDamageImmediateSelfBuffTalentDamageBuilderTargetCountThreshold ? Math.Sqrt((double)Constants.MeleeDamageImmediateSelfBuffTalentDamageBuilderTargetCountThreshold / struck.Count) : 1.0;
        for (int i = 0; i < struck.Count; i++)
        {
            ctx.ApplyDamage(hero, struck[i], amount * falloff, eruptionId, TalentName, canCrit: false, 0.0, 1.0);
        }
    }
}
