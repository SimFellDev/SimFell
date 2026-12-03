namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class IceDash : RimeAbility
{
    public IceDash(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => TriggerCooldown(ctx);
}
