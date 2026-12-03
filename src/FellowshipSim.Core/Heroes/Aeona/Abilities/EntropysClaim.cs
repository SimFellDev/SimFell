namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class EntropysClaim : AeonaAbility
{
    public const int ErosionEffectId = 2603;

    public AeonaDot Erosion { get; }

    public double BonusDurationSeconds { get; set; }

    public double MassRelayShare { get; set; }

    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    public event Action<SimulationContext>? EnhancedCast;

    public Func<SimulationContext, double> PeriodScaler { get; set; } = _ => 1.0;

    public EntropysClaim(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        Erosion = new AeonaDot(owner, ErosionEffectId, AbilityName, Constants.IntellectCoefficient, AbilityPeriod, AbilityDuration)
        {
            TicksAtApplication = true,
            InstancePerApplication = true,
        };
        Erosion.Dealt += (ctx, target, dealt, crit) =>
        {
            GainChrona(ctx, crit, Constants.ResourceGainPerTick, Constants.ResourceGainCritPerTick, target);
            if (MassRelayShare > 0) Aeona.MassRelay(ctx, this, dealt, MassRelayShare);
            else Aeona.Relay(ctx, this, dealt);
        };
    }

    public void SetCharges(int charges) => SetCooldown(AbilityCooldown, charges);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        if (target is not { IsSleeping: false }) return;
        var now = ctx.CurrentTime;
        if (Enhanced(now)) EnhancedCast?.Invoke(ctx);
        Erosion.Apply(ctx, target, AbilityDuration + BonusDurationSeconds, periodScaler: PeriodScaler(ctx));
    }
}
