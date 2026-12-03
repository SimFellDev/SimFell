namespace FellowshipSim.Core.Domain;

public readonly record struct HealingDone(double Amount, double Overheal, bool IsCrit, bool IsPeriodic)
{
    public double Raw => Amount + Overheal;
}
