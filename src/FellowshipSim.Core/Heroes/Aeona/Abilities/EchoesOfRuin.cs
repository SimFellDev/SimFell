namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1887: "Release splinters of ruinous energy into the target and up to 2 additional nearby enemies, dealing (56.2%
/// of Intellect) magic damage every 3 seconds over 21 seconds. DEFERRED FATE: RELAY ... Generates 6 Chrona. Critical Strike
/// chance to generate 9 Chrona." Cast 2 s (hasted), 9 Mana. Each enemy struck takes a hit of effect 2617 (the ability's ID in
/// the logs, <c>Constants.DamageIntellectCoefficient</c>) and the damage over time effect 2616 (<see cref="Splinters"/>).
/// Continuum Shift's enhanced cast strikes up to 20 enemies. Combat logs (PFtrX9RZJxmv1QfT fight 2): 177 hits of 1887 and
/// 1,960 ticks of 1002616 at 77 casts.
/// </summary>
public partial class EchoesOfRuin : AeonaAbility
{
    /// <summary>Game data: effect 2616, the damage over time; tagged <c>EffectLogic.CarryOverDuration</c>.</summary>
    public const int SplintersEffectId = 2616;

    /// <summary>
    /// The most of the time left a refresh of <see cref="Splinters"/> adds, as a share of its 21 s. Combat logs: each of 320
    /// refreshdebuff events of 1002616 over six slices adds the time left or 6300 ms, whichever is less (PFtrX9RZJxmv1QfT fight
    /// 2 @ 79.176: 5,661 ms left, 26,661 ms; @ 93.512: 6,664 ms left, 27,300 ms; 3ZFzwxmn4JaYqR12 fight 1: 15 whole and 110 at
    /// 6300 ms).
    /// </summary>
    public const double SplintersCarryOverShare = 0.3;

    /// <summary>
    /// Game data: <c>stackPeriodResetPolicy</c> NeverReset of effect 2616: a refresh keeps the tick timing. Absent from the
    /// generated data of 2026-10-30; a generated field replaces it.
    /// </summary>
    public const bool SplintersResetsPeriodOnApplication = false;

    /// <summary>The enemies a cast strikes: "the target and up to 2 additional nearby enemies".</summary>
    public const int Targets = 3;

    /// <summary>The damage over time on each enemy struck.</summary>
    public AeonaDot Splinters { get; }

    /// <summary>True while the next cast is Continuum Shift's enhanced one (Continuum Shift sets it).</summary>
    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    /// <summary>Raised as an enhanced cast resolves (Continuum Shift spends its buff).</summary>
    public event Action<SimulationContext>? EnhancedCast;

    /// <summary>The period scaler of the next application (Chrono Trigger's tick rate).</summary>
    public Func<SimulationContext, double> PeriodScaler { get; set; } = _ => 1.0;

    private bool _chronaGained;

    public EchoesOfRuin(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        Splinters = new AeonaDot(owner, SplintersEffectId, AbilityName, Constants.DotIntellectCoefficient, Constants.DotTickInterval,
            Constants.DotDuration)
        {
            CarryOverShare = SplintersCarryOverShare,
            RestartsPeriodOnApplication = SplintersResetsPeriodOnApplication,
        };
        Dealt += (ctx, target, dealt, crit) =>
        {
            Aeona.Relay(ctx, this, dealt);
            if (_chronaGained) return;
            _chronaGained = true;
            GainChrona(ctx, crit, Constants.DotResourceGainPerCast, Constants.DotResourceGainPerCastCrit, target);
        };
        Splinters.Dealt += (ctx, _, dealt, _) => Aeona.Relay(ctx, this, dealt);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        if (target is not { IsSleeping: false }) return;
        var now = ctx.CurrentTime;
        bool enhanced = Enhanced(now);
        if (enhanced) EnhancedCast?.Invoke(ctx);
        int most = enhanced ? Talents.ContinuumShift.Constants.CastedProjectileDamageIncreaseDebuffTalentDamageAbilityBuffInstantSingleTargetDamageAndDotMaxTargets : Targets;
        var struck = new List<EnemyTarget> { target };
        foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx))
        {
            if (struck.Count >= most) break;
            if (enemy != target) struck.Add(enemy);
        }
        _chronaGained = false;
        double scaler = PeriodScaler(ctx);
        foreach (var enemy in struck)
        {
            DealReported(ctx, enemy);
            Splinters.Apply(ctx, enemy, periodScaler: scaler);
        }
    }
}
