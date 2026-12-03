namespace FellowshipSim.Core.Customization.CommonAbilities;

public class ConjurePortal : RelicPower
{
    public const int AbilityId = 1504;
    public const string AbilityName = "Conjure Portal";
    public const double CooldownSeconds = 120.0;
    public const double GlobalCooldown = 1.5;

    public ConjurePortal(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        GlobalCooldownSeconds = GlobalCooldown;
        GlobalCooldownScalesWithHaste = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
