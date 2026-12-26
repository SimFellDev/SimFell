namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class Attack : MaraAbility
{
    public event Action<SimulationContext, EnemyTarget>? Swung;

    public Attack(Mara owner) : base(owner, AbilityId, AbilityName)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.AgilityCoefficient;
        SetCooldown(tuned.SwingTimer, scalesWithHaste: true);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IsAutoAttack = true;
        IgnoresGcd = true;
        UnusableInStealth = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is not { IsSleeping: false }) return;
        DealDamage(ctx, target);
        Swung?.Invoke(ctx, target);
    }
}
