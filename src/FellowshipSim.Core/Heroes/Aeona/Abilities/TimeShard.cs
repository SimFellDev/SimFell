namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1889: "Hurl a fragment of condensed time at target enemy, dealing (228% of Intellect) magic damage to it.
/// DEFERRED FATE: RELAY 100% of any damage dealt by Time Shard heals an ally within your Aura of Deferred Fate. The lowest
/// health ally is preferred. Generates 6 Chrona. Critical Strike chance to generate 9 Chrona." Cast 1.5 s (hasted), 1 Mana.
/// Continuum Shift's enhanced cast (<see cref="Enhanced"/>) takes twice the cast time, deals 10 times the damage, gains 10
/// times the Chrona and heals every member for its damage (Mass Relay at 1). Combat logs (PFtrX9RZJxmv1QfT fight 2 @ 23.983):
/// an enhanced Time Shard of 47,798 heals each of the 4 members 52,577 (1.1 with Vestige of Eternity).
/// </summary>
public partial class TimeShard : AeonaAbility
{
    /// <summary>Raised as each Time Shard hit lands (Quickening, Kind Rewind), with its target and crit.</summary>
    public event Action<SimulationContext, EnemyTarget, bool>? Landed;

    /// <summary>True while the next cast is Continuum Shift's enhanced one (Continuum Shift sets it).</summary>
    public Func<SimTime, bool> Enhanced { get; set; } = _ => false;

    /// <summary>The crit chance a hit on the enemy adds now (Chrono Trigger: 1 while Unfolding Doom is on it).</summary>
    public Func<EnemyTarget, SimTime, double> ExtraCritChance { get; set; } = (_, _) => 0.0;

    /// <summary>Raised as an enhanced cast resolves (Continuum Shift spends its buff).</summary>
    public event Action<SimulationContext>? EnhancedCast;

    // The crit of the hit landing now: Hit comes just before the hit's onLanded.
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
