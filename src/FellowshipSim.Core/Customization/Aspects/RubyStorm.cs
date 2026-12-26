namespace FellowshipSim.Core.Customization.Aspects;

public partial class RubyStorm : Aspect
{
    public const int DamageEffectId = 90;
    public static readonly ProcKey ProcKey = ProcKey.Of("ruby_storm");

    public override int Id => AspectId;
    public override string Name => AspectName;

    public override void Bind(Hero hero)
    {
        var storm = new Storm(hero, ForRank(Tuned.HealthPercentageAsDamageByRank));
        var rppm = new RealPpm(ProcKey, Tuned.AspectProcsPerMinute);
        hero.OnCastCompleted += (ability, target, _) =>
        {
            if (target == null || !ability.TargetedOffensive || hero.SimContext is not { } ctx || !rppm.Roll(hero, ctx)) return;
            var enemies = ctx.Outcomes.SelectTargets(storm.DamageLogId, ctx.ActiveEnemies, ctx);
            for (var i = 0; i < enemies.Count; i++) storm.DealDamage(ctx, enemies[i]);
        };
    }

    private sealed class Storm : Ability
    {
        public Storm(Hero owner, double healthShare) : base(owner, LogIds.Effect(DamageEffectId), AspectName)
        {
            BaseCoefficient = healthShare;
        }

        protected override double ScalingStat(SimTime now) => Owner.MaxHealth(now);

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
