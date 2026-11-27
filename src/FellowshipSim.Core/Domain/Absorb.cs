namespace FellowshipSim.Core.Domain;

/// <summary>
/// An absorb on a party member (<see cref="PartyMember.Absorbs"/>): its caster, its effect ID, the amount it has left, its
/// consumption scaler, its end and its ability. A hit's share taken by the absorb lowers <see cref="Amount"/> by the share
/// times <see cref="ConsumptionScaler"/> (game data <c>CRAbsorbEffectComponent.AbsorbConsumptionScaler</c>).
/// </summary>
public sealed class Absorb(Actor caster, int effectId, double amount, double consumptionScaler, SimTime endTime, Ability? ability = null)
{
    public Actor Caster { get; } = caster;

    public int EffectId { get; } = effectId;

    /// <summary>The amount the absorb has left.</summary>
    public double Amount { get; internal set; } = amount;

    public double ConsumptionScaler { get; } = consumptionScaler;

    /// <summary>The absorb's end: an extension moves it (Vigour's Enlightened Soul on Luminous Barrier).</summary>
    public SimTime EndTime { get; set; } = endTime;

    /// <summary>The ability that applied the absorb: its row in a sim's healing (<see cref="Engine.HealingReport"/>). Null for an absorb of no ability.</summary>
    public Ability? Ability { get; } = ability;

    /// <summary>The part of the hit being taken now that the absorb took (<see cref="PartyMember.TakeByAbsorbs"/>).</summary>
    internal double TakenInHit { get; set; }

    /// <summary>The consumption scaler in the hit being taken now, with its crit roll's factor.</summary>
    internal double ScalerInHit { get; set; }

    /// <summary>True while the absorb has an amount left and its end has not come.</summary>
    public bool IsActive(SimTime now) => Amount > 0 && now < EndTime;
}
