namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class EntropysClaim : AeonaAbility
{
    public const int ErosionEffectId = 2603;

    public AeonaDot Erosion { get; }

    public double BonusDurationSeconds { get; set; }

    public double? MassRelayShare { get; set; }

    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    public event Action<SimulationContext>? EnhancedCast;

    public Func<SimulationContext, double> PeriodScaler { get; set; } = _ => 1.0;

    public EntropysClaim(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        ManaCost = tuned.AbilityCost;
        Erosion = new AeonaDot(owner, ErosionEffectId, AbilityName, tuned.IntellectCoefficient, tuned.AbilityPeriod, tuned.AbilityDuration)
        {
            TicksAtApplication = true,
            InstancePerApplication = true,
        };
        Erosion.Dealt += (ctx, target, dealt, crit) =>
        {
            GainChrona(ctx, crit, Tuned.ResourceGainPerTick, Tuned.ResourceGainCritPerTick, target);
            if (MassRelayShare is { } share) Aeona.MassRelay(ctx, this, dealt, share);
            else Aeona.Relay(ctx, this, dealt);
        };
    }

    public void SetCharges(int charges) => ChangeCooldown(addedCharges: charges - DefaultCharges);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        PayCosts(ctx);
        if (target is not { IsSleeping: false }) return;
        var now = ctx.CurrentTime;
        if (Enhanced(now)) EnhancedCast?.Invoke(ctx);
        Erosion.Apply(ctx, target, Tuned.AbilityDuration + BonusDurationSeconds, periodScaler: PeriodScaler(ctx));
    }
}
