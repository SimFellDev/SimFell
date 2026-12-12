using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ForcedProcs(IOutcomeSource inner, Func<ProcKey, bool?> forceProc) : OutcomeSourceDecorator(inner)
{
    public List<ProcRoll> Rolls { get; } = new();

    public List<double> ChancesOf(ProcKey key) => Rolls.Where(r => r.Key == key).Select(r => r.Chance).ToList();

    public override bool RollProc(ProcKey procKey, double chance, SimulationContext ctx, EnemyTarget? target = null)
    {
        Rolls.Add(new ProcRoll(procKey, chance));
        return forceProc(procKey) ?? Inner.RollProc(procKey, chance, ctx, target);
    }
}
