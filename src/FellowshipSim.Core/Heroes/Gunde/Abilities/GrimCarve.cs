namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class GrimCarve : GundeAbility
{
    public const int Spins = 3;
    public const double FirstSpinSeconds = 0.167;
    public const double SpinIntervalSeconds = 0.467;

    public int SpinCount { get; set; } = Spins;

    public List<Func<SimulationContext, double>> CastCritChanceBonuses { get; } = new();

    public GrimCarve(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageStrengthCoefficientPerHit;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = Constants.DamageScalingTargetCountThreshold;
        RendShare = Constants.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var rend = BeginRend(ctx);
        double crit = 0.0;
        foreach (var bonus in CastCritChanceBonuses) crit += bonus(ctx);
        for (int i = 0; i < SpinCount; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(FirstSpinSeconds + i * SpinIntervalSeconds),
                c => RendingPulse(c, rend, AreaTargets(c, target), extraCritChance: crit > 0.0 ? _ => crit : null), Name);
        }
    }
}
