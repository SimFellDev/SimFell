using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ScriptedIncomingHits(IOutcomeSource inner) : OutcomeSourceDecorator(inner)
{
    public IncomingHitOutcome Outcome { get; set; } = IncomingHitOutcome.Hit;

    public List<IncomingHitChances> Chances { get; } = new();

    public override IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx)
    {
        Chances.Add(chances);
        return Outcome;
    }

    public override double RollIncomingSpread(double spread, SimulationContext ctx) => 1.0;

    public bool AbsorbCrit { get; set; }

    public List<double> AbsorbCritChances { get; } = new();

    public override bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx)
    {
        AbsorbCritChances.Add(chance);
        return AbsorbCrit;
    }
}
