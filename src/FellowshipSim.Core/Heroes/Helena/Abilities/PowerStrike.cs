namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class PowerStrike : HelenaAbility
{
    public const double ReductionSeconds = 2.0;

    public List<Func<SimulationContext, EnemyTarget, double>> TargetMultipliers { get; } = new();

    public event Action<SimulationContext>? Struck;

    public PowerStrike(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldSlam), tuned.ReductionSeconds));
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldThrow), tuned.ReductionSeconds));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is { IsSleeping: false })
        {
            var multiplier = 1.0;
            foreach (var bonus in TargetMultipliers) multiplier *= bonus(ctx, target);
            DealDamage(ctx, target, damageMultiplier: multiplier);
        }
        ApplyVeteranOfWar(ctx);
        Struck?.Invoke(ctx);
    }
}
