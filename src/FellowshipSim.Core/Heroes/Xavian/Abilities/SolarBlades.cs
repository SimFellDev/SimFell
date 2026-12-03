namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SolarBlades : XavianAbility
{
    public event Action<SimulationContext, EnemyTarget, double>? MainTargetHit;

    public event Action<SimulationContext, IReadOnlyList<EnemyTarget>>? Struck;

    public SolarBlades(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        var enemies = Area(ctx, target);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        double falloff = Falloff(struck.Count, Constants.DamageScalingTargetCountThreshold);
        for (int i = 0; i < struck.Count; i++)
        {
            var enemy = struck[i];
            if (enemy == target)
            {
                DealDamage(ctx, enemy, Constants.MainTargetDamageScaler, onLanded: (c, dealt) => MainTargetHit?.Invoke(c, enemy, dealt));
            }
            else
            {
                DealDamage(ctx, enemy, falloff);
            }
        }
        Struck?.Invoke(ctx, struck);
        Xavian.GrantSwiftReprieval(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
