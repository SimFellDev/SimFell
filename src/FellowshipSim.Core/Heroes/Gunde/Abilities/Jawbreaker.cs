namespace FellowshipSim.Core.Heroes.Gunde.Abilities;

public partial class Jawbreaker : GundeAbility
{
    public const double CooldownSeconds = 16.0;

    public Jawbreaker(Gunde owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(Tunings.Of<Tuning>().CooldownSeconds);
        IgnoresCooldownRecovery = true;
        IgnoresCooldownReduction = true;
        IgnoresGcd = true;
        Interrupts = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        if (target is { IsCasting: true }) ctx.Interrupt(target);
        TriggerCooldown(ctx);
    }
}
