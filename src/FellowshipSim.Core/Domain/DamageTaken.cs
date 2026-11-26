namespace FellowshipSim.Core.Domain;

/// <summary>
/// The result of an enemy's hit on a party member (<see cref="SimulationContext.DealDamageTo"/>), in the combat log's
/// terms: <see cref="Unmitigated"/> = <see cref="Amount"/> + <see cref="Mitigated"/> + <see cref="Absorbed"/>.
/// <see cref="Mitigated"/> has <see cref="Blocked"/> in it. A miss, a dodge or a parry is 0 in each.
/// </summary>
/// <param name="Unmitigated">The raw amount, times the enemy's crit multiplier on a crit.</param>
/// <param name="Mitigated">The amount the member's terms took off, block and <see cref="StatType.DamageMitigationScale"/> among them.</param>
/// <param name="Blocked">The amount block took off.</param>
/// <param name="Absorbed">The amount the member's absorbs took.</param>
/// <param name="Amount">The amount to the member's health.</param>
public readonly record struct DamageTaken(double Unmitigated, double Mitigated, double Blocked, double Absorbed, double Amount,
    IncomingHitOutcome Outcome);
