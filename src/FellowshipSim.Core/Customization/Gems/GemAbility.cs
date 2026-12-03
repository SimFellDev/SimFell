namespace FellowshipSim.Core.Customization.Gems;

public sealed class GemAbility(Hero owner, int id, string name) : Ability(owner, id, name)
{
    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
