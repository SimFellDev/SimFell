namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class HammerStorm : TariqAbility
{
    public const int MaxSpins = 3;
    public const double SpinRamp = 1.35;
    public const string LightningName = "Thunder Call: Hammer Storm";
    private static readonly TallyName LightningTallyName = TallyName.Of(LightningName);

    private int _spins;
    private int _channel;
    private bool _stopped;
    private SimTime _castTime;
    private double _spinPeriod;
    private double _castMultiplier = 1.0;
    private double _castCritChance;

    public HammerStorm(Tariq owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.StrengthCoefficient;
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ChannelTicksOnStart = true;
        ChannelQueuesNextCast = true;
        AoeTargetThreshold = tuned.TargetThresholdForDamageScale;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal) =>
        CanPay(ctx, Tariq.FocusedWrath.Cost(Tuned.AbilityCost, ctx.CurrentTime), explain, out refusal);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        _castMultiplier = Tariq.FocusedWrath.Spend(Tuned.AbilityCost, ctx) * CastDamageMultiplier;
        _castCritChance = CurrentCast?.CritChance ?? 0.0;
        _spins = 0;
        _channel++;
        _stopped = false;
        _castTime = ctx.CurrentTime;
        _spinPeriod = Tuned.AbilityChannelTick / (1.0 + Owner.GetHaste(ctx.CurrentTime));
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (_spins > 0) return;
        Spin(ctx, target);
        var channel = _channel;
        for (var k = 1; k < Tuned.MaxSpins; k++)
        {
            ctx.ScheduleAt(_castTime + SimTime.FromSeconds(k * _spinPeriod), c =>
            {
                if (channel == _channel && !_stopped) Spin(c, target);
            }, Name);
        }
    }

    public override void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped)
    {
        if (clipped) _stopped = true;
    }

    private void Spin(SimulationContext ctx, EnemyTarget target)
    {
        var ramp = Math.Pow(Tuned.SpinRamp, _spins++);
        var multiplier = _castMultiplier * ramp;
        var area = WildSwing.AreaAround(ctx, target);
        DealToEach(ctx, ctx.Outcomes.SelectTargets(DamageLogId, area, ctx), Tuned.TargetThresholdForDamageScale, multiplier, extraCritChance: _castCritChance);
        var hero = Tariq;
        if (!hero.IsCharged(ctx.CurrentTime)) return;
        DealToEach(ctx, ctx.Outcomes.SelectTargets(DamageLogId, area, ctx), Tuned.LightningTargetThresholdForDamageScale,
            multiplier * Tuned.LightningStrengthCoefficient / Tuned.StrengthCoefficient,
            overrideName: LightningTallyName, extraCritChance: _castCritChance + hero.LightningCritChance);
    }
}
