namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public partial class SearingBlaze : ArdeosAbility
{
    public SearingBlazeDot Dot { get; }

    public SearingBlaze(Ardeos owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        Dot = new SearingBlazeDot(owner);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (target != null) Ardeos.Dots.Apply(ctx, Dot, target);
    }
}
