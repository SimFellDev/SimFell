namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class DoubleStrike : GundeAbility
{
    public const int Hits = 2;

    public DoubleStrike(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageStrengthCoefficientPerHit;
        RendShare = Constants.PerTargetAccumulatedBleedDamageToDotScaler;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var rend = BeginRend(ctx);
        if (target is { IsSleeping: false }) RendingPulse(ctx, rend, Enumerable.Repeat(target, Hits).ToArray());
    }
}
