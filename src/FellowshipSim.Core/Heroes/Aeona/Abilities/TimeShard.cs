namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class TimeShard : AeonaAbility
{
    public event Action<SimulationContext, EnemyTarget, bool>? Landed;

    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    public Func<EnemyTarget, SimTime, double> ExtraCritChance { get; set; } = (_, _) => 0.0;

    public event Action<SimulationContext>? EnhancedCast;

    private bool _landingCrit;

    public TimeShard(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Constants.IntellectCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        ManaCost = AbilityCost;
        Hit += (in DamageContext hit) => _landingCrit = hit.IsCrit;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default)
    {
        var cast = base.GetAdjustedCastTime(now);
        return Enhanced(now) ? SimTime.FromSeconds(cast.TotalSeconds * Constants.DamageAbilityBuffCastedSingleTargetProjectileDurationMultiplier) : cast;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayCosts(ctx);
        if (target is not { IsSleeping: false }) return;
        bool enhanced = Enhanced(ctx.CurrentTime);
        if (enhanced) EnhancedCast?.Invoke(ctx);
        DealDamage(ctx, target, enhanced ? Constants.DamageAbilityBuffCastedSingleTargetProjectileDamageMultiplier : 1.0,
            onLanded: (c, dealt) => OnLanded(c, target, dealt, enhanced), extraCritChance: ExtraCritChance(target, ctx.CurrentTime));
    }

    private void OnLanded(SimulationContext ctx, EnemyTarget target, double dealt, bool enhanced)
    {
        if (dealt <= 0) return;
        double chrona = enhanced ? Constants.DamageAbilityBuffCastedSingleTargetProjectileResourceMultiplier : 1.0;
        GainChrona(ctx, _landingCrit, Constants.ResourceGain * chrona, Constants.ResourceGainCrit * chrona, target);
        if (enhanced) Aeona.MassRelay(ctx, this, dealt, 1.0);
        else Aeona.Relay(ctx, this, dealt);
        Landed?.Invoke(ctx, target, _landingCrit);
    }
}
