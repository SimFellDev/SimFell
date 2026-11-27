namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>Ability 1080: "Recall your Blue Flutterfly to you." No cost (<see cref="FluttercallProtect"/> has the effects).</summary>
public partial class FluttercallEmbrace : SylvieAbility
{
    public FluttercallEmbrace(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory) { }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => Sylvie.Protect.Recall(ctx);
}
