using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ScriptedHeals(IOutcomeSource inner) : OutcomeSourceDecorator(inner)
{
    public HealOutcome Outcome { get; set; } = new(false, 1.0);

    public List<HealRequest> Requests { get; } = new();

    public override HealOutcome ResolveHeal(in HealRequest heal, SimulationContext ctx)
    {
        Requests.Add(heal);
        return Outcome;
    }
}
