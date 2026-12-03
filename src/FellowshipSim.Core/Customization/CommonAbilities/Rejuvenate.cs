namespace FellowshipSim.Core.Customization.CommonAbilities;

public class Rejuvenate : RelicPower
{
    public const int AbilityId = 189;
    public const string AbilityName = "Rejuvenate";
    public const double CooldownSeconds = 120.0;

    public const double MaxHealthFraction = 0.4;

    public Rejuvenate(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        HealHealthShare(ctx, ctx.MemberOf(Owner), MaxHealthFraction);
    }
}
