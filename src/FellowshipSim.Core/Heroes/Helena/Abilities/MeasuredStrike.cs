namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class MeasuredStrike : HelenaAbility
{
    public const double ReductionSeconds = 2.0;

    public MeasuredStrike(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        AoeTargetThreshold = tuned.DamageScalingTargetCountThreshold;
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldSlam), tuned.ReductionSeconds));
        VeteranOfWarReductions.Add(new VeteranOfWarReduction(typeof(ShieldThrow), tuned.ReductionSeconds));
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        DealAoeDamage(ctx, Enemies(ctx, target));
        ApplyVeteranOfWar(ctx);
    }
}
