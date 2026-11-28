using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The Dune's Grace (1002855) and The Wolf's Guile (1002857) against the combat logs, over the Vigour, Sylvie and Aeona
/// slices of data/fights. Each aura comes with the hero's defensive ability, between the hero's casts; the replay applies and
/// removes it at the log's events. Synced at the casts alone, the engine lacked The Dune's Grace at 74 magic hits under the
/// log's aura, each at 2.000 of the log's damage after mitigation, and had it at 40 hits outside it, each at 0.500. Each
/// hit's engine aura is read at the hit. One hit under The Dune's Grace is at 2.000: 6kgmhLZnRB73H2zP fight 1 (Sylvie) at
/// 810.855 s, ability 633, where the log's aura is up from 804.845 s and the engine's is down. Without the fights it does
/// nothing.
/// </summary>
public class ProtectiveEnchantAuraLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task The_Defensive_Perk_Auras_Are_Up_At_The_Logs_Hits_Under_Them()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int duneLogId = LogIds.Effect(TheDune.BuffEffectId), wolfLogId = LogIds.Effect(TheWolf.BuffEffectId);
        var under = new Dictionary<int, List<double>> { [duneLogId] = new(), [wolfLogId] = new() };
        var mismatched = new Dictionary<int, int> { [duneLogId] = 0, [wolfLogId] = 0 };
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero is "Vigour" or "Sylvie" or "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var engineUp = new Dictionary<(long, int), HashSet<int>>();
                hero.OnIncomingHit += (h, ctx) => engineUp[((long)Math.Round(ctx.CurrentTime.TotalSeconds * 1000), h.AbilityId)] =
                    hero.Auras.Active(ctx.CurrentTime).Select(a => a.LogId).Where(id => id == duneLogId || id == wolfLogId).ToHashSet();
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (int logId in under.Keys)
                {
                    var events = script.Observations.Auras.Where(a => a.AbilityId == logId && a.Target.Id == playerId).OrderBy(a => a.Time).ToList();
                    if (events.Count == 0) continue;
                    foreach (var pair in result.HitsTaken)
                    {
                        var log = pair.Log;
                        if (!log.SumHolds || log.Overkill > 0 || pair.LogAfterMitigation < 20 || pair.EngineAfterMitigation <= 0) continue;
                        if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                        if (logId == duneLogId && pair.School != DamageSchool.Magic) continue;
                        if (!engineUp.TryGetValue(((long)Math.Round(log.Time * 1000), log.AbilityId), out var up)) continue;
                        // The log's state at the hit: its latest event of the aura 1 ms or more before it.
                        var last = events.LastOrDefault(a => a.Time <= log.Time - 0.001);
                        bool logUp = last != null && last.IsGain;
                        if (logUp != up.Contains(logId)) mismatched[logId]++;
                        if (logUp) under[logId].Add(pair.EngineAfterMitigation / pair.LogAfterMitigation);
                    }
                }
            }
        }
        static double Median(List<double> l) => l.Count == 0 ? double.NaN : l.Order().ElementAt(l.Count / 2);
        foreach (var (id, l) in under)
            output.WriteLine($"{id}: hits under the log's aura {l.Count}, median {Median(l):F4}, at 2.0 {l.Count(r => r is > 1.9 and < 2.1)}; engine state off the log's {mismatched[id]}");
        if (under.Values.All(l => l.Count == 0)) return;
        Assert.Equal(1.0, Median(under[duneLogId]), 3);
        Assert.Equal(1, under[duneLogId].Count(r => r is > 1.9 and < 2.1));
        Assert.Equal(1.0, Median(under[wolfLogId]), 3);
        Assert.Equal((735, 944, 2, 2), (under[duneLogId].Count, under[wolfLogId].Count, mismatched[duneLogId], mismatched[wolfLogId]));
    }
}
