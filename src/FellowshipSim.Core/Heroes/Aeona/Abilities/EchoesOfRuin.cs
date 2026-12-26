namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class EchoesOfRuin : AeonaAbility
{
    public const int SplintersEffectId = 2616;

    public const double SplintersCarryOverShare = 0.3;

    public const bool SplintersResetsPeriodOnApplication = false;

    public const int Targets = 3;

    public AeonaDot Splinters { get; }

    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    public event Action<SimulationContext>? EnhancedCast;

    public Func<SimulationContext, double> PeriodScaler { get; set; } = _ => 1.0;

    private readonly Talents.ContinuumShift.Tuning _continuumShift;

    private bool _chronaGained;

    public EchoesOfRuin(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        _continuumShift = Tunings.Of<Talents.ContinuumShift.Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.DamageIntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = tuned.AbilityCost;
        Splinters = new AeonaDot(owner, SplintersEffectId, AbilityName, tuned.DotIntellectCoefficient, tuned.DotTickInterval,
            tuned.DotDuration)
        {
            CarryOverShare = tuned.SplintersCarryOverShare,
            RestartsPeriodOnApplication = SplintersResetsPeriodOnApplication,
        };
        Dealt += (ctx, target, dealt, crit) =>
        {
            Aeona.Relay(ctx, this, dealt);
            if (_chronaGained) return;
            _chronaGained = true;
            GainChrona(ctx, crit, Tuned.DotResourceGainPerCast, Tuned.DotResourceGainPerCastCrit, target);
        };
        Splinters.Dealt += (ctx, _, dealt, _) => Aeona.Relay(ctx, this, dealt);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        if (target is not { IsSleeping: false }) return;
        var now = ctx.CurrentTime;
        var enhanced = Enhanced(now);
        if (enhanced) EnhancedCast?.Invoke(ctx);
        var most = enhanced ? _continuumShift.CastedProjectileDamageIncreaseDebuffTalentDamageAbilityBuffInstantSingleTargetDamageAndDotMaxTargets : Tuned.Targets;
        var struck = new List<EnemyTarget> { target };
        foreach (var enemy in ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx))
        {
            if (struck.Count >= most) break;
            if (enemy != target) struck.Add(enemy);
        }
        _chronaGained = false;
        var scaler = PeriodScaler(ctx);
        foreach (var enemy in struck)
        {
            DealReported(ctx, enemy);
            Splinters.Apply(ctx, enemy, periodScaler: scaler);
        }
    }
}
