namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class EarthfistBarrage : MeikoFinisher
{
    public const int Punches = 4;
    public const double EarthfallMultiplier = 2.0;

    public const double HealDamageShare = 0.5;

    public event Action<SimulationContext, EnemyTarget>? Punched;

    public double UppercutMultiplier { get; set; } = 1.0;

    public double ExplosionTargetThreshold { get; set; }

    private double _channelMultiplier = 1.0;
    private int _strikes;

    public EarthfistBarrage(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Fist, Technique.Kick)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.AgilityCoefficient;
        SetChannel(AbilityChannelTime, AbilityChannelTick);
        ChannelTicksOnStart = true;
    }

    public override double ChannelTickPeriodFor(SimulationContext ctx) => AbilityChannelTick * (1.0 + Owner.GetHaste(ctx.CurrentTime));

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        bool earthfall = Meiko.ConsumeCharge(RisingEarth.Earthfall, ctx, refundAfterSeconds: AbilityChannelTime);
        _channelMultiplier = (earthfall ? EarthfallMultiplier : 1.0) * CastDamageMultiplier;
        _strikes = 0;
        var channelEnd = ctx.CurrentTime + SimTime.FromSeconds(AbilityChannelTime);
        if (Owner.GlobalCooldownEndTime < channelEnd) Owner.GlobalCooldownEndTime = channelEnd;
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (target is not { IsSleeping: false }) return;
        bool uppercut = _strikes++ >= Punches;
        double multiplier = _channelMultiplier * (uppercut ? Constants.FinalHitAgilityCoefficient / Constants.AgilityCoefficient * UppercutMultiplier : 1.0);
        double dealt = DealDamage(ctx, target, multiplier);
        if (dealt > 0) HealAmount(ctx, ctx.HeroMember, HealDamageShare * dealt);
        Punched?.Invoke(ctx, target);
        if (uppercut && ExplosionTargetThreshold > 0) Explode(ctx, target, multiplier);
    }

    private void Explode(SimulationContext ctx, EnemyTarget target, double multiplier)
    {
        var nearby = ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemiesExcept(target), ctx);
        int count = nearby.Count(e => e != target);
        if (count == 0) return;
        double falloff = count > ExplosionTargetThreshold ? Math.Sqrt(ExplosionTargetThreshold / count) : 1.0;
        foreach (var enemy in nearby)
        {
            if (enemy != target) DealDamage(ctx, enemy, multiplier * falloff);
        }
    }
}
