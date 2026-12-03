namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class Gust : MeikoAbility
{
    public Gust(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
