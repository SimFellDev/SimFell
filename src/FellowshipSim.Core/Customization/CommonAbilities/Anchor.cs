namespace FellowshipSim.Core.Customization.CommonAbilities;

public class Anchor : Ability
{
    public const int AbilityId = 597;
    public const string AbilityName = "Anchor";
    public const double CastTimeSeconds = 0.667;
    public const double CooldownSeconds = 0.667;

    public Anchor(Hero owner) : base(owner, AbilityId, AbilityName)
    {
        CastTime = SimTime.FromSeconds(CastTimeSeconds);
        CastTimeScalesWithHaste = false;
        SetCooldown(CooldownSeconds);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
