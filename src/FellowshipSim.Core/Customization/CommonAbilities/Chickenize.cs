namespace FellowshipSim.Core.Customization.CommonAbilities;

public class Chickenize : Ability
{
    public const int AbilityId = 1478;
    public const string AbilityName = "Chickenize!";
    public const double CooldownSeconds = 180.0;

    public Chickenize(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        SetCooldown(CooldownSeconds);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
