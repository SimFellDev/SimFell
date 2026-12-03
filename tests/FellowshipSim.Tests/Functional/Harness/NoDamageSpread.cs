using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class NoDamageSpread(IOutcomeSource inner) : OutcomeSourceDecorator(inner)
{
    public override HitOutcome ResolveHit(in HitRequest hit, SimulationContext ctx) => Inner.ResolveHit(hit, ctx) with { Spread = 1.0 };
}
