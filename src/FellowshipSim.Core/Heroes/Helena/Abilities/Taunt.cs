namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class Taunt : HelenaAbility
{
    public Taunt(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
