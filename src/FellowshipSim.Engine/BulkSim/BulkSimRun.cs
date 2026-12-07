using System.Reflection;
using FellowshipSim.Core;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.BulkSim;

public static class BulkSimRun
{
    public static async Task<BulkSimReport> RunAsync(ISimEngine engine, IReadOnlyList<BulkSimEntry> entries, IProgress<BulkSimProgress>? progress = null,
        CancellationToken ct = default)
    {
        var sims = entries.Select(e => e.Sim()).ToList();
        var rows = new List<BulkSimRow>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            progress?.Report(new BulkSimProgress(sims[i].Profile.Build.Name, i, entries.Count));
            var result = await engine.SimulateAsync(sims[i].Profile, sims[i].Settings, null, ct);
            rows.Add(RowOf(entries[i], sims[i], result));
        }
        return new BulkSimReport(GamePatch.Current, DateTime.UtcNow, rows);
    }

    private static BulkSimRow RowOf(BulkSimEntry entry, SimProfile sim, SimResult result)
    {
        string name = BulkSimEntry.HeroOf(sim)!;
        var role = GameHeroData.ByName(name)?.Role ?? throw new SimEngineException($"{name} has no hero record.");
        var hero = Catalog.Heroes[name];
        return new BulkSimRow(name, role, Constant(hero, "HeroColor"), Constant(hero, "HeroPortrait"), sim.Profile.Build.Name, entry.Profile,
            result.Iterations, result.MeanDps, result.Margin,
            role is Role.Tank or Role.Healer ? result.MeanHps : null,
            role is Role.Tank ? result.MeanDtps : null);
    }

    private static string Constant(Type hero, string name) =>
        hero.GetField(name, BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue() as string
        ?? throw new SimEngineException($"{hero.Name} has no {name}.");
}
