namespace FellowshipSim.Core.Customization.CommonAbilities;

public class Revive : Ability
{
    public const int AbilityId = 22;
    public const string AbilityName = "Revive";
    public const double CastTimeSeconds = 2.0;
    public const double CooldownSeconds = 300.0;

    public const double HealthShare = 0.4;

    public Revive(Hero owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Relic)
    {
        CastTime = SimTime.FromSeconds(CastTimeSeconds);
        SetCooldown(CooldownSeconds);
        TargetKind = AbilityTargetKind.DeadMember;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (ctx.Revive(CastTargetMember(ctx), HealthShare)) TriggerCooldown(ctx);
    }
}
