using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Bluey's Gambit on the protected ally against the combat logs, over the Helena slices of data/fights. Effect 1422 has no
/// log event; the log has Fluttercall: Protect (1001485) on Helena. Her hits under it from a Sylvie with talent 26 (Bluey's
/// Gambit: bpjNZLD3v2GJAkWB fight 2, 2,484 hits) read 1.000 of the log's damage after mitigation with the 0.95; on patch
/// 0.5.0.0 they read 1.053 without it (dBgbn8wD1RxL7Kma fight 9 and pWmcV42K39GHTLQX fight 23,
/// data/research/tank-healer/tank-residue/Helena-mit-nooak.txt). Her hits under it from a Sylvie without the talent (8,538
/// hits) read 1.000 with no term. Without the fights it does nothing.
/// </summary>
public class BlueysGambitLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task The_Protected_Ally_Takes_Five_Percent_Less_From_A_Sylvie_With_The_Talent()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var withTalent = new List<double>();
        var without = new List<double>();
        int protectId = LogIds.Effect(FluttercallProtect.ProtectEffectId);
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Helena", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                // Fluttercall: Protect on the player: each span's start, end and giver.
                var spans = new List<(double From, double To, int Giver)>();
                using (var doc = JsonDocument.Parse(raw))
                {
                    double f0 = doc.RootElement.GetProperty("fight").GetProperty("startTime").GetDouble();
                    var open = new Dictionary<int, double>();
                    foreach (var e in doc.RootElement.GetProperty("events").EnumerateArray())
                    {
                        if (!e.TryGetProperty("targetID", out var t) || t.GetInt32() != playerId) continue;
                        if (!e.TryGetProperty("abilityGameID", out var a) || a.ValueKind != JsonValueKind.Number || (int)a.GetDouble() != protectId) continue;
                        string type = e.GetProperty("type").GetString() ?? "";
                        int giver = e.GetProperty("sourceID").GetInt32();
                        double time = (e.GetProperty("timestamp").GetDouble() - f0) / 1000.0;
                        if (type == "applybuff") open[giver] = time;
                        else if (type == "removebuff" && open.Remove(giver, out double from)) spans.Add((from, time, giver));
                    }
                    foreach (var (giver, from) in open) spans.Add((from, double.PositiveInfinity, giver));
                }
                if (spans.Count == 0) continue;
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var pair in result.HitsTaken)
                {
                    var log = pair.Log;
                    if (!log.SumHolds || log.Overkill > 0 || pair.LogAfterMitigation < 20 || pair.EngineAfterMitigation <= 0) continue;
                    if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                    var span = spans.FirstOrDefault(s => log.Time > s.From && log.Time < s.To);
                    if (span.Giver == 0) continue;
                    bool talent = script.Players.TryGetValue(span.Giver.ToString(), out var giver) && giver.Talents.Contains(BlueysGambit.TalentId);
                    (talent ? withTalent : without).Add(pair.EngineAfterMitigation / pair.LogAfterMitigation);
                }
            }
        }
        static double Median(List<double> l) => l.Order().ElementAt(l.Count / 2);
        output.WriteLine($"under Protect from a Sylvie with the talent: {withTalent.Count}, median {(withTalent.Count > 0 ? Median(withTalent) : 0):F4}; without: {without.Count}, median {(without.Count > 0 ? Median(without) : 0):F4}");
        if (withTalent.Count + without.Count == 0) return;
        Assert.Equal(1.0, Median(withTalent), 3);
        Assert.Equal(1.0, Median(without), 3);
        Assert.Equal((2484, 8538), (withTalent.Count, without.Count));
    }
}
