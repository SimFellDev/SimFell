using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

/// <summary>
/// An outcome source whose heals have the crit and spread a test gives, rolling nothing: every other call goes to the
/// wrapped source. The requests the heals asked with are in <see cref="Requests"/>.
/// </summary>
public sealed class ScriptedHeals(IOutcomeSource inner) : OutcomeSourceDecorator(inner)
{
    /// <summary>The outcome of the next heals.</summary>
    public HealOutcome Outcome { get; set; } = new(false, 1.0);

    public List<HealRequest> Requests { get; } = new();

    public override HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx)
    {
        Requests.Add(heal);
        return Outcome;
    }
}
