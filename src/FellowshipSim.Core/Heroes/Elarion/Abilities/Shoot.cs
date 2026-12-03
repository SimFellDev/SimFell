namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class Shoot : ElarionAbility
{
    public const double ShotSeconds = 1.5;

    public Shoot(Elarion owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        SetCooldown(ShotSeconds, scalesWithHaste: true);
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Owner.CurrentCast != null || Owner.CurrentChannel != null)
        {
            reason = explain ? $"{Name} waits for the cast or channel to end" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is { IsSleeping: false }) DealDamage(ctx, target);
    }
}
