namespace FellowshipSim.Core.Customization.CommonAbilities;

public class MajorDispel : Ability
{
    public const int AbilityId = 187;
    public const string AbilityName = "Major Dispel";
    public const double CooldownSeconds = 120.0;

    public MajorDispel(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        SetCooldown(CooldownSeconds);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
