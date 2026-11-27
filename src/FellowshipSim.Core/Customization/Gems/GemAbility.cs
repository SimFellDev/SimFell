namespace FellowshipSim.Core.Customization.Gems;

/// <summary>
/// A gem node's ability (<see cref="GemNode.Id"/>, <see cref="GemNode.Name"/>) as the source of a heal or absorb the node gives,
/// so a result's healing row has the node's name. It is never cast.
/// </summary>
public sealed class GemAbility(Hero owner, int id, string name) : Ability(owner, id, name)
{
    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
