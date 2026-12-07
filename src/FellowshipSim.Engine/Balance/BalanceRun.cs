using System.Reflection;
using FellowshipSim.Core;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Balance;

public static class BalanceRun
{
    public static async Task<BalanceReport> RunAsync(ISimEngine engine, BalancePlan plan, IProgress<BalanceProgress>? progress = null,
        CancellationToken ct = default)
    {
        var rows = new List<BalanceRow>(plan.Entries.Count);
        for (int i = 0; i < plan.Entries.Count; i++)
        {
            var entry = plan.Entries[i];
            progress?.Report(new BalanceProgress(entry.Hero, i, plan.Entries.Count));
            var sim = plan.SimProfileOf(entry);
            var result = await engine.SimulateAsync(sim.Profile, sim.Settings, null, ct);
            rows.Add(RowOf(entry, sim, result));
        }
        return new BalanceReport(GamePatch.Current, DateTime.UtcNow, DefaultDungeons.Default, plan.Settings, rows);
    }

    private static BalanceRow RowOf(BalanceEntry entry, SimProfile sim, SimResult result)
    {
        var role = GameHeroData.ByName(entry.Hero)?.Role ?? throw new SimEngineException($"{entry.Hero} has no hero record.");
        var hero = Catalog.Heroes[entry.Hero];
        return new BalanceRow(entry.Hero, role, Constant(hero, "HeroColor"), Constant(hero, "HeroPortrait"), entry.ProfileName, sim.Format(),
            result.Iterations, result.MeanDps, result.Margin,
            role is Role.Tank or Role.Healer ? result.MeanHps : null,
            role is Role.Tank ? result.MeanDtps : null);
    }

    private static string Constant(Type hero, string name) =>
        hero.GetField(name, BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string
        ?? throw new SimEngineException($"{hero.Name} has no {name}.");
}
