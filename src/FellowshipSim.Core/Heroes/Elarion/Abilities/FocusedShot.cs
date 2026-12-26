namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class FocusedShot : ElarionAbility
{
    public double FocusGainMultiplier { get; set; } = 1.0;

    public event Action<SimulationContext, EnemyTarget>? Landed;

    public FocusedShot(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().AgilityCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Elarion.GainFocus(Tuned.FocusGain * FocusGainMultiplier, ctx, target);
        DealDamage(ctx, target, onLanded: (c, dealt) =>
        {
            if (dealt > 0) Landed?.Invoke(c, target);
        });
    }
}
