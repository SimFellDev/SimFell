using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class FireToad : Legendary
{
    public override void Bind(Hero hero)
    {
        var frogs = hero.GetAbility<FireFrogs>();
        if (frogs == null) return;
        frogs.ToadChance = Constants.FireToadSpawnChance;
        frogs.ToadsPerCast = Constants.BonusFireToadNumToads;
        frogs.ToadExplosion = (ctx, target) =>
        {
            frogs.Attack.DealDamage(ctx, target, damageMultiplier: Constants.FireToadDamageScaler);
            var nearby = ctx.Outcomes.SelectTargets(frogs.Attack.DamageLogId, ctx.ActiveEnemiesExcept(target), ctx);
            int struck = nearby.Count + 1;
            double threshold = Constants.FireToadTargetCountDamageScalingThreshold;
            double falloff = struck > threshold ? Math.Sqrt(threshold / struck) : 1.0;
            foreach (var enemy in nearby) frogs.Attack.DealDamage(ctx, enemy, damageMultiplier: Constants.FireToadAoeDamageMultiplier * falloff);
        };
    }
}
