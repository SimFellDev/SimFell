namespace FellowshipSim.Core.Heroes.Helena.Abilities;

public partial class Charge : HelenaAbility
{
    public event Action<SimulationContext, EnemyTarget>? Impact;

    public Charge(Helena owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Tunings.Of<Tuning>().StrengthCoefficient;
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is not { IsSleeping: false }) return;
        DealDamage(ctx, target);
        Impact?.Invoke(ctx, target);
    }
}
