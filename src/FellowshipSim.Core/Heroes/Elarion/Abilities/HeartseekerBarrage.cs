using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class HeartseekerBarrage : ElarionAbility
{
    public double ArrowCritChance { get; set; }

    public double RicochetMultiplier { get; set; }

    public event Action<SimulationContext>? ArrowLanded;

    public HeartseekerBarrage(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        FocusCost = tuned.Cost;
        SetCooldown(AbilityCooldown);
        SetChannel(tuned.AbilityChannelTime, tuned.AbilityChannelTick);
        ChannelPartialFinalTick = false;
    }

    public void ExtendChannel(double seconds) => ChannelDuration += SimTime.FromSeconds(seconds);

    private int _arrow;
    private bool _impending;
    private CastBonuses _cast;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        _impending = Owner.Auras.HasAura(ImpendingHeartseeker.Buff, now);
        if (_impending) Owner.Auras.Remove(ImpendingHeartseeker.Buff, now);
        TriggerCooldown(ctx);
        Pay(ctx, CostAt(now));
        _arrow = 0;
        _cast = CastBonuses;
    }

    public override void OnChannelTick(SimulationContext ctx, EnemyTarget target, double fraction)
    {
        if (target is not { IsSleeping: false }) return;
        _arrow++;
        var multiplier = _cast.Damage * (_impending ? 1.0 + Tuned.ResetCooldownAndBuffAdditionalDamagePerProjectile * _arrow : 1.0);
        var crit = _cast.Crit + ArrowCritChance;
        DealDamage(ctx, target, damageMultiplier: multiplier, extraCritChance: crit, onLanded: (c, dealt) =>
        {
            if (dealt > 0) ArrowLanded?.Invoke(c);
        });
        if (RicochetMultiplier <= 0) return;
        var others = ctx.ActiveEnemiesExcept(target);
        if (others.Count == 0) return;
        var next = ctx.Outcomes.ChooseTarget(DamageLogId, others, ctx);
        if (next == null || next == target) return;
        DealDamage(ctx, next, damageMultiplier: multiplier * RicochetMultiplier, extraCritChance: crit);
    }

    public override void ResetState()
    {
        _arrow = 0;
        _impending = false;
    }
}
