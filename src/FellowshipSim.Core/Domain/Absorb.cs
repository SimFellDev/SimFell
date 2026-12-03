namespace FellowshipSim.Core.Domain;

public sealed class Absorb(Actor caster, int effectId, double amount, double consumptionScaler, SimTime endTime, Ability? ability = null)
{
    public Actor Caster { get; } = caster;

    public int EffectId { get; } = effectId;

    public double Amount { get; internal set; } = amount;

    public double ConsumptionScaler { get; } = consumptionScaler;

    public SimTime EndTime { get; set; } = endTime;

    public Ability? Ability { get; } = ability;

    internal double TakenInHit { get; set; }

    internal double ScalerInHit { get; set; }

    public bool IsActive(SimTime now) => Amount > 0 && now < EndTime;
}
