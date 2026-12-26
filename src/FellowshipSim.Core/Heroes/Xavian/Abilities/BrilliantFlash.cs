namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class BrilliantFlash : XavianAbility
{
    public const double TargetThreshold = 3;
    public const double EnhancedMainTargetMultiplier = 1.5;
    public const double EnhancedManaShare = 0.12;
    public const double BrilliantSpiritMana = 50;

    public event Action<SimulationContext, EnemyTarget>? Flashed;

    public event Action<SimulationContext>? SwiftReprievalConsumed;

    public event Action<SimulationContext, HealingDone>? SelfHealed;

    public event Action<SimulationContext, EnemyTarget, double>? Dealt;

    public BrilliantFlash(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().DamageStrengthCoefficient;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var now = ctx.CurrentTime;
        if (Xavian.SwiftReprievals(now) == 0 && !Xavian.Auras.HasAura(OmegaReprieval.Buff, now))
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs Swift Reprieval or Omega Reprieval" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        var hero = Xavian;
        var enhanced = hero.Auras.HasAura(OmegaReprieval.Buff, now);
        if (enhanced)
        {
            hero.Auras.ConsumeStack(OmegaReprieval.Buff, now);
            var enemies = Area(ctx, target);
            var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
            var others = 0;
            for (var i = 0; i < struck.Count; i++) if (struck[i] != target) others++;
            var falloff = Falloff(others, Tuned.TargetThreshold);
            for (var i = 0; i < struck.Count; i++)
            {
                var enemy = struck[i];
                var multiplier = enemy == target ? Tuned.EnhancedMainTargetMultiplier : falloff;
                DealDamage(ctx, enemy, multiplier, onLanded: (c, dealt) => Dealt?.Invoke(c, enemy, dealt));
            }
            hero.GainMana(hero.Tuned.HeroMaxMana * Tuned.EnhancedManaShare, ctx, target);
        }
        else
        {
            hero.Auras.ConsumeStack(Xavian.SwiftReprieval, now);
            SwiftReprievalConsumed?.Invoke(ctx);
            if (target is { IsSleeping: false }) DealDamage(ctx, target, onLanded: (c, dealt) => Dealt?.Invoke(c, target, dealt));
        }
        var selfHeal = Heal(ctx, ctx.HeroMember, Tuned.HealStrengthCoefficient * (enhanced ? Tuned.SelfTargetHealScaler : 1.0));
        SelfHealed?.Invoke(ctx, selfHeal);
        if (hero.RollBrilliantSpirit(ctx)) hero.GainMana(Tuned.BrilliantSpiritMana, ctx);
        Flashed?.Invoke(ctx, target);
        hero.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
