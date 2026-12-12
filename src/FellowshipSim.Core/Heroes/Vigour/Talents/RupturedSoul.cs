namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class RupturedSoul : Talent
{
    private sealed class Explosion(Vigour owner) : Ability(owner, TalentId, TalentName)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }

        public void Deal(SimulationContext ctx, EnemyTarget dying, double amount)
        {
            var nearby = ctx.ActiveEnemies.Where(e => e != dying).ToList();
            foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, nearby, ctx))
                ctx.ApplyDamage(Owner, enemy, amount, DamageLogId, TallyName, canCrit: false, 0.0, 1.0);
        }
    }

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        var explosion = new Explosion(vigour);
        vigour.Soulbrand.BrandedEnemyDied += (ctx, dying, ticksLeft, tickDamage) =>
        {
            vigour.GainRunes(Constants.DamageToAoeResourceGainMultiplier * ticksLeft * Abilities.Soulbrand.Constants.ResourceFractionGainPerTick, ctx);
            var remaining = ticksLeft * tickDamage;
            if (remaining > 0) explosion.Deal(ctx, dying, remaining * Constants.DamageToAoeRemainingDamageMultiplier);
        };
    }
}
