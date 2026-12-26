namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class EarthfistBarrage : MeikoFinisher
{
    public const int Punches = 4;
    public const double EarthfallMultiplier = 2.0;

    public const double HealDamageShare = 0.5;

    public event Action<SimulationContext, EnemyTarget>? Punched;

    public double UppercutMultiplier { get; set; } = 1.0;

    public double ExplosionTargetThreshold { get; set; }

    private double UppercutShare => BaseCoefficient > 0 ? Tuned.FinalHitAgilityCoefficient / BaseCoefficient : 0.0;

    private double _channelMultiplier = 1.0;
    private int _strikes;

    public EarthfistBarrage(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Fist, Technique.Kick)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ChannelTicksOnStart = true;
    }

    public override double ChannelTickPeriodFor(SimulationContext ctx) => Tuned.AbilityChannelTick * (1.0 + Owner.GetHaste(ctx.CurrentTime));

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        var earthfall = Meiko.ConsumeCharge(RisingEarth.Earthfall, ctx, refundAfterSeconds: Tuned.AbilityChannelTime);
        _channelMultiplier = (earthfall ? Tuned.EarthfallMultiplier : 1.0) * CastDamageMultiplier;
        _strikes = 0;
        var channelEnd = ctx.CurrentTime + SimTime.FromSeconds(Tuned.AbilityChannelTime);
        if (Owner.GlobalCooldownEndTime < channelEnd) Owner.GlobalCooldownEndTime = channelEnd;
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (target is not { IsSleeping: false }) return;
        var uppercut = _strikes++ >= Tuned.Punches;
        var multiplier = _channelMultiplier * (uppercut ? UppercutShare * UppercutMultiplier : 1.0);
        var dealt = DealDamage(ctx, target, multiplier);
        if (dealt > 0) HealAmount(ctx, ctx.HeroMember, Tuned.HealDamageShare * dealt);
        Punched?.Invoke(ctx, target);
        if (uppercut && ExplosionTargetThreshold > 0) Explode(ctx, target, multiplier);
    }

    private void Explode(SimulationContext ctx, EnemyTarget target, double multiplier)
    {
        var nearby = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx);
        var count = nearby.Count(e => e != target);
        if (count == 0) return;
        var falloff = count > ExplosionTargetThreshold ? Math.Sqrt(ExplosionTargetThreshold / count) : 1.0;
        foreach (var enemy in nearby)
        {
            if (enemy != target) DealDamage(ctx, enemy, multiplier * falloff);
        }
    }
}
