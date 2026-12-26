namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class DoubleStrike : GundeAbility
{
    public const int Hits = 2;

    public DoubleStrike(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageStrengthCoefficientPerHit;
        RendShare = tuned.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var rend = BeginRend(ctx);
        if (target is { IsSleeping: false }) RendingPulse(ctx, rend, Enumerable.Repeat(target, Tuned.Hits).ToArray());
    }
}
