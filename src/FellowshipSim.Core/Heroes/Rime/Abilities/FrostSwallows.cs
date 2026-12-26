namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FrostSwallows : RimeAbility
{
    public FrostSwallows(Rime owner) : this(owner, AbilityId, owner.Tunings.Of<Tuning>().IntellectCoefficient) { }

    protected FrostSwallows(Rime owner, int damageLogId, double coefficient) : base(owner, damageLogId, AbilityName)
    {
        BaseCoefficient = coefficient;
    }

    public override double BaseDamage(SimulationContext ctx, EnemyTarget? target, double damageMultiplier = 1.0) =>
        base.BaseDamage(ctx, target, damageMultiplier) * (1.0 + Tuned.BonusDamageFromSpiritCoefficient * Owner.SpiritPercent(ctx.CurrentTime));

    public void Attack(SimulationContext ctx, EnemyTarget target, int count)
    {
        if (target == null) return;
        for (var i = 0; i < count; i++) DealDamage(ctx, target);
    }

    public void AttackEnemies(SimulationContext ctx, int count)
    {
        for (var i = 0; i < count; i++)
        {
            var target = ctx.Outcomes.ChooseTarget(DamageLogId, ctx.ActiveEnemies, ctx);
            if (target != null) Attack(ctx, target, 1);
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => Attack(ctx, target, 1);
}
