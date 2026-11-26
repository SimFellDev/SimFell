namespace FellowshipSim.Core.Domain;

/// <summary>
/// An absorb on a party member (<see cref="PartyMember.Absorbs"/>): its caster, its effect ID, the amount it has left, its
/// consumption scaler and its end. A hit's share taken by the absorb lowers <see cref="Amount"/> by the share times
/// <see cref="ConsumptionScaler"/> (game data <c>CRAbsorbEffectComponent.AbsorbConsumptionScaler</c>).
/// </summary>
public sealed class Absorb(Actor caster, int effectId, double amount, double consumptionScaler, SimTime endTime)
{
    public Actor Caster { get; } = caster;

    public int EffectId { get; } = effectId;

    /// <summary>The amount the absorb has left.</summary>
    public double Amount { get; internal set; } = amount;

    public double ConsumptionScaler { get; } = consumptionScaler;

    public SimTime EndTime { get; } = endTime;

    /// <summary>The part of the hit being taken now that the absorb took (<see cref="PartyMember.TakeByAbsorbs"/>).</summary>
    internal double TakenInHit { get; set; }

    /// <summary>The consumption scaler in the hit being taken now, with its crit roll's factor.</summary>
    internal double ScalerInHit { get; set; }

    /// <summary>True while the absorb has an amount left and its end has not come.</summary>
    public bool IsActive(SimTime now) => Amount > 0 && now < EndTime;
}
