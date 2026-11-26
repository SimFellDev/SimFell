using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

/// <summary>
/// An outcome source whose incoming hits have the outcome a test gives, and spread 1: every other call goes to the wrapped
/// source. The chances each hit asked with are in <see cref="Chances"/>.
/// </summary>
public sealed class ScriptedIncomingHits(IOutcomeSource inner) : OutcomeSourceDecorator(inner)
{
    /// <summary>The outcome of the next hits.</summary>
    public IncomingHitOutcome Outcome { get; set; } = IncomingHitOutcome.Hit;

    public List<IncomingHitChances> Chances { get; } = new();

    public override IncomingHitOutcome ResolveIncomingHit(in IncomingHit hit, PartyMember member, in IncomingHitChances chances, SimulationContext ctx)
    {
        Chances.Add(chances);
        return Outcome;
    }

    public override double RollIncomingSpread(double spread, SimulationContext ctx) => 1.0;

    /// <summary>The result of the next absorbs' crit rolls.</summary>
    public bool AbsorbCrit { get; set; }

    /// <summary>The chances the absorbs' crit rolls asked with.</summary>
    public List<double> AbsorbCritChances { get; } = new();

    public override bool RollAbsorbCrit(Absorb absorb, double chance, SimulationContext ctx)
    {
        AbsorbCritChances.Add(chance);
        return AbsorbCrit;
    }
}
