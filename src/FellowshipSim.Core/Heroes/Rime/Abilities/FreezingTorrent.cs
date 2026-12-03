using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FreezingTorrent : RimeAbility
{
    public FreezingTorrent(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficientPerTick;
        SetCooldown(AbilityCooldown);
        SetChannel(AbilityChannelTime, AbilityChannelTick);
        ChannelTicksOnStart = true;
        ChannelPartialFinalTick = true;
        ChannelFinalTickAlways = true;
    }

    public void ExtendChannel(double seconds) => ChannelDuration += SimTime.FromSeconds(seconds);

    private bool _soulfrost;
    private FlightOfTheNavir? _flightOfTheNavir;

    public override void Connect() => _flightOfTheNavir = Rime.GetAbility<FlightOfTheNavir>();

    public bool FullFinalTick { get; set; }

    public override double ChannelTickPeriodFor(SimulationContext ctx) =>
        _soulfrost ? ChannelTickPeriodSeconds / SoulfrostTorrent.Constants.ChannelTickRateIncrease : ChannelTickPeriodSeconds;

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
        Rime.AddAnima(Constants.ResourceGainPerTick, ctx, target);
        if (!_soulfrost)
        {
            DealDamage(ctx, target, damageMultiplier: fraction);
            return;
        }
        DealDamage(ctx, target, damageMultiplier: fraction * SoulfrostTorrent.TickDamageScale(Owner, ctx.CurrentTime),
            extraCritChance: SoulfrostTorrent.Constants.CritChance);
    }
}
