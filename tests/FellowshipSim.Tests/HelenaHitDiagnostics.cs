using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class HelenaHitDiagnostics(ITestOutputHelper output)
{
    private readonly record struct HitKey(string Fight, int AbilityId);

    private readonly record struct HitRow(double Time, double Ratio, bool Block, string Name, double LogShare, double EngineShare, bool LogAbsorbed);

    [Fact]
    public async Task Hit_Shares_By_Row()
    {
        if (Environment.GetEnvironmentVariable("HELENA_HIT_DIAG") is not { Length: > 0 } list) return;
        var wanted = list.Split(',', StringSplitOptions.TrimEntries).ToHashSet();
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var builder = new StringBuilder();
        var rows = new Dictionary<HitKey, List<HitRow>>();
        foreach (var (report, fight, player) in library.ListDownloadedFights())
        {
            if (!wanted.Contains($"{report}#{fight}")) continue;
            var raw = await library.GetRawFightBytesAsync(null, report, fight, player);
            foreach (var participant in ReplayScriptBuilder.Players(raw).Where(p => p.Id == player && p.Hero == "Helena"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, participant.Id));
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var duration = script.DurationSeconds;
                foreach (var hit in result.HitsTaken)
                {
                    if (!hit.Log.SumHolds || hit.Log.Unmitigated <= 0 || hit.Engine.Unmitigated <= 0) continue;
                    if (hit.Engine.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) continue;
                    var logShare = hit.LogAfterMitigation / hit.Log.Unmitigated;
                    var engineShare = (hit.Engine.Amount + hit.Engine.Absorbed) / hit.Engine.Unmitigated;
                    if (logShare <= 0) continue;
                    var key = new HitKey($"{report}#{fight}", hit.Log.AbilityId);
                    if (!rows.TryGetValue(key, out var hitRows)) rows[key] = hitRows = new();
                    hitRows.Add(new(hit.Log.Time / Math.Max(1, duration), engineShare / logShare, hit.Engine.Outcome == IncomingHitOutcome.Block, hit.Log.AbilityName, logShare, engineShare, hit.Log.Absorbed > 0));
                }
            }
        }
        static double Median(IEnumerable<double> values) { var sorted = values.Order().ToArray(); return sorted.Length == 0 ? double.NaN : sorted[sorted.Length / 2]; }
        static double Quantile(IEnumerable<double> values, double quantile) { var sorted = values.Order().ToArray(); return sorted.Length == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Length - 1, quantile * sorted.Length)]; }
        builder.AppendLine("fight\tid\tname\thits\tmedian engine/log share\tp10\tp90\tfirst half\tsecond half\tunblocked\tblocked\tlog share median\tengine share median\twith log absorb");
        foreach (var ((fightName, id), hitRows) in rows.OrderBy(r => r.Key.Fight).ThenByDescending(r => r.Value.Count))
        {
            if (hitRows.Count < 10) continue;
            var ratios = hitRows.Select(x => x.Ratio).ToList();
            builder.AppendLine($"{fightName}\t{id}\t{hitRows[0].Name}\t{hitRows.Count}\t{Median(ratios):F3}\t{Quantile(ratios, 0.1):F3}\t{Quantile(ratios, 0.9):F3}\t{Median(hitRows.Where(x => x.Time < 0.5).Select(x => x.Ratio)):F3}\t{Median(hitRows.Where(x => x.Time >= 0.5).Select(x => x.Ratio)):F3}\t" +
                          $"{Median(hitRows.Where(x => !x.Block).Select(x => x.Ratio)):F3}\t{Median(hitRows.Where(x => x.Block).Select(x => x.Ratio)):F3}\t{Median(hitRows.Select(x => x.LogShare)):F4}\t{Median(hitRows.Select(x => x.EngineShare)):F4}\t{hitRows.Count(x => x.LogAbsorbed)}");
        }
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp14-helena", "hit-diagnostics.txt");
        File.WriteAllText(path, builder.ToString());
        output.WriteLine(builder.ToString());
    }
}
