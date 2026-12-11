namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class Shoot : ElarionAbility
{
    public Shoot(Elarion owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        SetCooldown(Constants.SwingTimer, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IsAutoAttack = true;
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
