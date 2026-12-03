namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class Taunt : XavianAbility
{
    public Taunt(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
