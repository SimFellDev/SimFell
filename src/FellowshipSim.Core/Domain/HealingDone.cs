namespace FellowshipSim.Core.Domain;

/// <summary>
/// A heal's result: the health it restored, its overhealing, its crit and whether it is a periodic heal's tick.
/// <see cref="Amount"/> + <see cref="Overheal"/> is the heal before the member's missing health limits it, as a log's
/// <c>heal</c> event has <c>amount</c> and <c>overheal</c>.
/// </summary>
public readonly record struct HealingDone(double Amount, double Overheal, bool IsCrit, bool IsPeriodic)
{
    /// <summary>The heal before the member's missing health limits it.</summary>
    public double Raw => Amount + Overheal;
}
