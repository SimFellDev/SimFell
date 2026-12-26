namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class SolarBlades : XavianAbility
{
    public event Action<SimulationContext, EnemyTarget, double>? MainTargetHit;

    public event Action<SimulationContext, IReadOnlyList<EnemyTarget>>? Struck;

    public SolarBlades(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = tuned.AbilityCost;
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayMana(ctx);
        var enemies = Area(ctx, target);
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);
        var falloff = Falloff(struck.Count, Tuned.DamageScalingTargetCountThreshold);
        for (var i = 0; i < struck.Count; i++)
        {
            var enemy = struck[i];
            if (enemy == target)
            {
                DealDamage(ctx, enemy, Tuned.MainTargetDamageScaler, onLanded: (c, dealt) => MainTargetHit?.Invoke(c, enemy, dealt));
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
