using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public sealed class ForcedProcs(IOutcomeSource inner, Func<string, bool?> forceProc) : OutcomeSourceDecorator(inner)
{
    public List<(string Key, double Chance)> Rolls { get; } = new();

    public List<double> ChancesOf(string key) => Rolls.Where(r => r.Key == key).Select(r => r.Chance).ToList();

    public override bool RollProc(string procKey, double chance, SimulationContext ctx, EnemyTarget? target = null)
    {
        Rolls.Add((procKey, chance));
        return forceProc(procKey) ?? Inner.RollProc(procKey, chance, ctx, target);
    }
}
