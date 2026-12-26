namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public partial class LashingStormkick : MeikoFinisher
{
    public const double StormfallMultiplier = 2.0;

    public const double HealDamageShare = 0.5;

    public static readonly SimTime ReplayHealGather = SimTime.FromSeconds(0.004);

    public event Action<SimulationContext, EnemyTarget, double>? Kicked;

    public event Action<SimulationContext, int, bool>? KickLanded;

    public LashingStormkick(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory, Technique.Kick, Technique.Fist)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        AoeTargetThreshold = tuned.TargetThresholdForDamageScale;
        owner.OnDamageDealtBy(DamageLogId, Landed);
        owner.OnDamageDealtBy(Talents.PerfectStorm.DamageId, Landed);
    }

    private double _toHeal;
    private int _landed;
    private bool _stormfall;
    private bool _healDue;

    private bool _kicking;

    private void Landed(in DamageContext hit)
    {
        _toHeal += hit.Amount;
        _landed++;
        if (_kicking || _healDue || hit.SimContext is not { } ctx) return;
        GatherHeal(ctx);
    }

    private void HealDealt(SimulationContext ctx)
    {
        var amount = Tuned.HealDamageShare * _toHeal;
        var landed = _landed;
        _toHeal = 0;
        _landed = 0;
        if (amount > 0) HealAmount(ctx, ctx.HeroMember, amount);
        if (landed > 0) KickLanded?.Invoke(ctx, landed, _stormfall);
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        var stormfall = Meiko.ConsumeCharge(RisingStorm.Stormfall, ctx);
        _stormfall = stormfall;
        var multiplier = stormfall ? Tuned.StormfallMultiplier : 1.0;
        Kick(ctx, target, multiplier);
        Kicked?.Invoke(ctx, target, multiplier);
    }

    public void Kick(SimulationContext ctx, EnemyTarget target, double damageMultiplier, int? damageId = null, TallyName? name = null)
    {
        _kicking = true;
        DealAoeDamage(ctx, ctx.ActiveEnemies.Count == 0 ? [target] : ctx.ActiveEnemies, damageMultiplier, overrideId: damageId, overrideName: name);
        _kicking = false;
        if (_healDue) return;
        if (Meiko.FollowsLog && _landed > 0) GatherHeal(ctx);
        else if (!Meiko.FollowsLog) HealDealt(ctx);
    }

    private void GatherHeal(SimulationContext ctx)
    {
        _healDue = true;
        ctx.Schedule(ReplayHealGather, c =>
        {
            _healDue = false;
            HealDealt(c);
        }, AbilityName);
    }

    public void Reset()
    {
        _toHeal = 0;
        _landed = 0;
        _stormfall = false;
        _healDue = false;
    }
}
