namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class Cyclone : MeikoAbility
{
    public Cyclone(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
