namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1876: "Erode the vitality of target enemy, dealing (249.2% of Intellect) magic damage every 1.5 seconds over 6
/// seconds as their life force begins to slip away. DEFERRED FATE: RELAY 100% of any damage dealt by Entropy's Claim heals an
/// ally within your Aura of Deferred Fate. The lowest health ally is preferred. Each time Entropy's Claim deals damage, it
/// generates 4 Chrona. Critical Strike chance to generate 6 Chrona." Cast 1.5 s (hasted), 20 s cooldown, 73 Mana. The ticks
/// are effect 2603 (<see cref="Erosion"/>), and its heals have the ability's ID. Combat logs (PFtrX9RZJxmv1QfT fight 2): 763
/// ticks of 1002603 and 763 heals of 1876 at 1.100 of their damage.
/// </summary>
public partial class EntropysClaim : AeonaAbility
{
    /// <summary>Game data: effect 2603, the damage over time (EffectType.Dot, preset HeroMagicalOT).</summary>
    public const int ErosionEffectId = 2603;

    /// <summary>The damage over time on the target.</summary>
    public AeonaDot Erosion { get; }

    /// <summary>Seconds added to each application (Mass Entropy).</summary>
    public double BonusDurationSeconds { get; set; }

    /// <summary>
    /// The share of a tick's damage each living member is healed for (Karmic Dispersion's Mass Relay); 0 for the Relay to
    /// one member.
    /// </summary>
    public double MassRelayShare { get; set; }

    /// <summary>True while the next cast is Continuum Shift's enhanced one (Continuum Shift sets it).</summary>
    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    /// <summary>Raised as an enhanced cast resolves (Continuum Shift spends its buff).</summary>
    public event Action<SimulationContext>? EnhancedCast;

    /// <summary>The period scaler of the next application (Chrono Trigger's tick rate).</summary>
    public Func<SimulationContext, double> PeriodScaler { get; set; } = _ => 1.0;

    public EntropysClaim(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        SetCooldown(AbilityCooldown);
        ManaCost = AbilityCost;
        // Each application ticks at once: 505 of 505 applications of 1002603 have a tick 0.033 to 0.034 s after it (median)
        // over the nine slices of NOTES.md, and the next ticks a period apart from it (PFtrX9RZJxmv1QfT fight 2 @ 24.820:
        // ticks at 24.856, 25.554, 26.254). Echoes of Ruin's 1002616 and Entropic Burst's 1002819 have none.
        // Effect 2603 has no StackingType, so a second Claim on one enemy is an instance of its own with its own ticks and
        // removal (game data, effect 2603; n7zxK8harZT2wjDB fight 9, enemy 38.1). Effect 2603 has
        // RecaptureSourceAttributesBeforeEveryExecution: each tick reads the hero's attributes then (no SnapshotsSource).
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

    /// <summary>Sets the charges (Mass Entropy).</summary>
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
