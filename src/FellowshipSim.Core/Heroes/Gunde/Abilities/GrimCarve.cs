namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class GrimCarve : GundeAbility
{
    public const int Spins = 3;
    public const double FirstSpinSeconds = 0.167;
    public const double SpinIntervalSeconds = 0.467;

    public int SpinCount { get; set; }

    public List<Func<SimulationContext, double>> CastCritChanceBonuses { get; } = new();

    public GrimCarve(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageStrengthCoefficientPerHit;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
        RendShare = tuned.PerTargetAccumulatedBleedDamageToDotScaler;
        SpinCount = tuned.Spins;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var rend = BeginRend(ctx);
        var crit = 0.0;
        foreach (var bonus in CastCritChanceBonuses) crit += bonus(ctx);
        for (var i = 0; i < SpinCount; i++)
        {
            ctx.Schedule(SimTime.FromSeconds(Tuned.FirstSpinSeconds + i * Tuned.SpinIntervalSeconds),
                c => RendingPulse(c, rend, AreaTargets(c, target), extraCritChance: crit > 0.0 ? _ => crit : null), Name);
        }
    }
}
