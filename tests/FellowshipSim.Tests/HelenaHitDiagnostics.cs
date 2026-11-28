using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// With <c>HELENA_HIT_DIAG</c> set to a comma-separated list of <c>&lt;report&gt;#&lt;fight&gt;</c>: each Helena hit taken of
/// those fights' exact replays, the log's share after mitigation (<see cref="HitTakenPair.LogAfterMitigation"/> /
/// unmitigated) beside the engine's (health lost plus absorbed, over unmitigated), by enemy ability, written to <c>data/research/tank-healer/wp14-helena/hit-diagnostics.txt</c> with a summary of each row: the
/// median of the engine's share over the log's, its spread, and the medians of the fight's first and second halves and of
/// the blocked and unblocked hits. Without it the test does nothing.
/// </summary>
public class HelenaHitDiagnostics(ITestOutputHelper output)
{
    [Fact]
    public async Task Hit_Shares_By_Row()
    {
        if (Environment.GetEnvironmentVariable("HELENA_HIT_DIAG") is not { Length: > 0 } list) return;
        var wanted = list.Split(',', StringSplitOptions.TrimEntries).ToHashSet();
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var sb = new StringBuilder();
        var rows = new Dictionary<(string Fight, int Id), List<(double T, double Ratio, bool Block, string Name, double LogShare, double EngineShare, bool LogAbsorbed)>>();
        foreach (var (report, fight, player) in library.ListDownloadedFights())
        {
            if (!wanted.Contains($"{report}#{fight}")) continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, report, fight, player);
            foreach (var p in ReplayScriptBuilder.Players(raw).Where(p => p.Id == player && p.Hero == "Helena"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, p.Id));
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                double duration = script.DurationSeconds;
                foreach (var h in result.HitsTaken)
                {
                    if (!h.Log.SumHolds || h.Log.Unmitigated <= 0 || h.Engine.Unmitigated <= 0) continue;
                    if (h.Engine.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry) continue;
                    double logShare = h.LogAfterMitigation / h.Log.Unmitigated;
                    double engineShare = (h.Engine.Amount + h.Engine.Absorbed) / h.Engine.Unmitigated;
                    if (logShare <= 0) continue;
                    var key = ($"{report}#{fight}", h.Log.AbilityId);
                    if (!rows.TryGetValue(key, out var l)) rows[key] = l = new();
                    l.Add((h.Log.Time / Math.Max(1, duration), engineShare / logShare, h.Engine.Outcome == IncomingHitOutcome.Block, h.Log.AbilityName, logShare, engineShare, h.Log.Absorbed > 0));
                }
            }
        }
        static double Median(IEnumerable<double> v) { var a = v.Order().ToArray(); return a.Length == 0 ? double.NaN : a[a.Length / 2]; }
        static double Q(IEnumerable<double> v, double q) { var a = v.Order().ToArray(); return a.Length == 0 ? double.NaN : a[(int)Math.Min(a.Length - 1, q * a.Length)]; }
        sb.AppendLine("fight\tid\tname\thits\tmedian engine/log share\tp10\tp90\tfirst half\tsecond half\tunblocked\tblocked\tlog share median\tengine share median\twith log absorb");
        foreach (var ((fightName, id), l) in rows.OrderBy(r => r.Key.Fight).ThenByDescending(r => r.Value.Count))
        {
            if (l.Count < 10) continue;
            var r = l.Select(x => x.Ratio).ToList();
            sb.AppendLine($"{fightName}\t{id}\t{l[0].Name}\t{l.Count}\t{Median(r):F3}\t{Q(r, 0.1):F3}\t{Q(r, 0.9):F3}\t{Median(l.Where(x => x.T < 0.5).Select(x => x.Ratio)):F3}\t{Median(l.Where(x => x.T >= 0.5).Select(x => x.Ratio)):F3}\t" +
                          $"{Median(l.Where(x => !x.Block).Select(x => x.Ratio)):F3}\t{Median(l.Where(x => x.Block).Select(x => x.Ratio)):F3}\t{Median(l.Select(x => x.LogShare)):F4}\t{Median(l.Select(x => x.EngineShare)):F4}\t{l.Count(x => x.LogAbsorbed)}");
        }
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "wp14-helena", "hit-diagnostics.txt");
        File.WriteAllText(path, sb.ToString());
        output.WriteLine(sb.ToString());
    }
}
