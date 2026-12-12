using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class BlueysGambitLogTests(ITestOutputHelper output)
{
    private readonly record struct ProtectSpan(double From, double To, int Giver);

    [Fact]
    public async Task The_Protected_Ally_Takes_Five_Percent_Less_From_A_Sylvie_With_The_Talent()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var withTalent = new List<double>();
        var without = new List<double>();
        var protectId = LogIds.Effect(FluttercallProtect.ProtectEffectId);
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Helena", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var spans = new List<ProtectSpan>();
                using (var doc = JsonDocument.Parse(raw))
                {
                    var fightStart = doc.RootElement.GetProperty("fight").GetProperty("startTime").GetDouble();
                    var open = new Dictionary<int, double>();
                    foreach (var logEvent in doc.RootElement.GetProperty("events").EnumerateArray())
                    {
                        if (!logEvent.TryGetProperty("targetID", out var targetId) || targetId.GetInt32() != playerId) continue;
                        if (!logEvent.TryGetProperty("abilityGameID", out var abilityId) || abilityId.ValueKind != JsonValueKind.Number || (int)abilityId.GetDouble() != protectId) continue;
                        var type = logEvent.GetProperty("type").GetString() ?? "";
                        var giver = logEvent.GetProperty("sourceID").GetInt32();
                        var time = (logEvent.GetProperty("timestamp").GetDouble() - fightStart) / 1000.0;
                        if (type == "applybuff") open[giver] = time;
                        else if (type == "removebuff" && open.Remove(giver, out var from)) spans.Add(new ProtectSpan(from, time, giver));
                    }
                    foreach (var (giver, from) in open) spans.Add(new ProtectSpan(from, double.PositiveInfinity, giver));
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
                    var talent = script.Players.TryGetValue(span.Giver.ToString(), out var giver) && giver.Talents.Contains(BlueysGambit.TalentId);
                    (talent ? withTalent : without).Add(pair.EngineAfterMitigation / pair.LogAfterMitigation);
                }
            }
        }
        static double Median(List<double> values) => values.Order().ElementAt(values.Count / 2);
        output.WriteLine($"under Protect from a Sylvie with the talent: {withTalent.Count}, median {(withTalent.Count > 0 ? Median(withTalent) : 0):F4}; without: {without.Count}, median {(without.Count > 0 ? Median(without) : 0):F4}");
        if (withTalent.Count + without.Count == 0) return;
        Assert.Equal(1.0, Median(withTalent), 3);
        Assert.Equal(1.0, Median(without), 3);
        Assert.Equal(2484, withTalent.Count);
        Assert.Equal(8538, without.Count);
    }
}
