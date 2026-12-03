namespace FellowshipSim.Core.Customization.CommonAbilities;

public class RelicTeleport : Ability
{
    public const int AbilityId = 1506;
    public const string AbilityName = "Relic Teleport";

    public RelicTeleport(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) { }
}
