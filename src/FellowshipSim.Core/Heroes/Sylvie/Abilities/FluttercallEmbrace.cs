namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallEmbrace : SylvieAbility
{
    public FluttercallEmbrace(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory) { }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => Sylvie.Protect.Recall(ctx);
}
