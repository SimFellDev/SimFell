using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FreezingTorrent : RimeAbility
{
    public FreezingTorrent(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        var tuned = Tunings.Of<Tuning>();
        BaseCoefficient = tuned.IntellectCoefficientPerTick;
        _soulfrostTorrent = Tunings.Of<SoulfrostTorrent.Tuning>();
        SetCooldown(AbilityCooldown);
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ChannelTicksOnStart = true;
        ChannelPartialFinalTick = true;
        ChannelFinalTickAlways = true;
    }

    public void ExtendChannel(double seconds) => ChannelDuration += SimTime.FromSeconds(seconds);

    private readonly SoulfrostTorrent.Tuning _soulfrostTorrent;
    private bool _soulfrost;
    private FlightOfTheNavir? _flightOfTheNavir;

    public override void Connect() => _flightOfTheNavir = Rime.GetAbility<FlightOfTheNavir>();

    public bool FullFinalTick { get; set; }

    public override double ChannelTickPeriodFor(SimulationContext ctx) =>
        _soulfrost ? ChannelTickPeriodSeconds / _soulfrostTorrent.ChannelTickRateIncrease : ChannelTickPeriodSeconds;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        _soulfrost = Rime.Auras.HasAura(SoulfrostTorrent.Buff, ctx.CurrentTime);
        if (_soulfrost) Rime.Auras.Remove(SoulfrostTorrent.Buff, ctx.CurrentTime);
    }

    public override void OnChannelEnd(SimulationContext ctx, EnemyTarget target, bool clipped) => _soulfrost = false;

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (FullFinalTick) fraction = 1.0;
        _flightOfTheNavir?.CommandSwallow(ctx);
        Rime.AddAnima(Tuned.ResourceGainPerTick, ctx, target);
        if (!_soulfrost)
        {
            DealDamage(ctx, target, damageMultiplier: fraction);
            return;
        }
        DealDamage(ctx, target, damageMultiplier: fraction * (_soulfrostTorrent.DamageScaleBase + Owner.CritChance(ctx.CurrentTime)),
            extraCritChance: _soulfrostTorrent.CritChance);
    }
}
