using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FrostBolt : RimeAbility
{
    public event Action<SimulationContext, EnemyTarget, double>? Landed;

    public FrostBolt(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Rime.AddAnima(Tuned.ResourceGain, ctx, target);
        DealDamage(ctx, target, onLanded: (c, dealt) => Landed?.Invoke(c, target, dealt));
    }
}
