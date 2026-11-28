using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Aeona's Stagger of her own hits against the combat logs, over the Aeona slices of data/fights. Her staggered part of a
/// hit is an <c>absorbed</c> event of Aura of Deferred Fate (1002739) with Aeona as its source: a hook's part after the
/// absorbs, outside the hit's <c>amount</c> (driver 0x1450DCF40, listener 0x1452C85F0). With no pool left the log's H before
/// Stagger is <c>amount</c> − the absorbs' parts + the part, and the part is 0.3 of it. With Stagger alone the log's damage
/// after mitigation is <c>amount</c> + the part: read as an absorb's part, the part was out of the log's T, and the engine's
/// T over it read 1.43 (0.7 of the hit). A hit the absorbs take whole has no part, at 2,492 of the 2,494 hits with a pool
/// left. The 2 others are 2FWA9pVC1MjLKTzv fight 3 at 445.478 s (ability 813, part 4,622, pool left 494) and
/// B8djLF1Gp9qbyzNx fight 23 at 774.630 s (ability 2374, part 6,732, pool left 820). Without the fights it does nothing.
/// </summary>
public class AeonaOwnStaggerLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Her_Own_Staggered_Part_Is_In_The_Logs_Damage_After_Mitigation()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var alone = new List<(double Replay, double AmountAlone, double Share)>();
        var withAbsorbs = new List<(double Replay, double ShareOfH, double ShareOfT)>();
        int poolLeft = 0, poolLeftWithPart = 0;
        int auraId = LogIds.Effect(DeferredFate.AuraEffectId);
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                // Her own parts of Aura of Deferred Fate, by the hit's attacker and ability.
                var ownParts = script.Observations.Absorbed.Where(a => a.Target == playerId && a.Source == playerId && a.AbilityId == auraId)
                    .GroupBy(a => (a.Attacker, a.HitAbilityId ?? 0)).ToDictionary(g => g.Key, g => g.ToList());
                double OwnPart(LogHitTaken hit)
                {
                    double sum = 0;
                    foreach (int id in new[] { hit.AbilityId, hit.AbilityId - LogIds.EffectOffset })
                    {
                        if (!ownParts.TryGetValue((hit.Source, id), out var parts)) continue;
                        sum += parts.Where(p => Math.Abs(p.Time - hit.Time) <= 0.0015).Sum(p => p.Amount);
                    }
                    return sum;
                }
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var pair in result.HitsTaken)
                {
                    var log = pair.Log;
                    if (!log.SumHolds || log.Overkill > 0 || log.HealthAmount + log.Absorbed < 20 || pair.EngineAfterMitigation <= 0) continue;
                    if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                    double part = OwnPart(log);
                    if (log.AbsorbLeft is > 0)
                    {
                        poolLeft++;
                        if (part > 0) poolLeftWithPart++;
                        continue;
                    }
                    if (log.AbsorbLeft is not 0 || part <= 0) continue;
                    double engine = pair.EngineAfterMitigation;
                    double absorbs = log.Absorbed - part;
                    if (absorbs <= 1) alone.Add((engine / pair.LogAfterMitigation, engine / log.HealthAmount, part / (log.HealthAmount + part)));
                    else withAbsorbs.Add((engine / pair.LogAfterMitigation, part / (log.HealthAmount - absorbs + part), part / (log.HealthAmount + part)));
                }
            }
        }
        static double Median(IEnumerable<double> xs) { var l = xs.Order().ToList(); return l.Count == 0 ? double.NaN : l[l.Count / 2]; }
        output.WriteLine($"Stagger alone: {alone.Count}, engine T over the log's T {Median(alone.Select(s => s.Replay)):F4}, over amount alone "
            + $"{Median(alone.Select(s => s.AmountAlone)):F4}, part over amount + part {Median(alone.Select(s => s.Share)):F4}");
        output.WriteLine($"Stagger with absorbs: {withAbsorbs.Count}, engine T over the log's T {Median(withAbsorbs.Select(s => s.Replay)):F4}, part over H before "
            + $"Stagger {Median(withAbsorbs.Select(s => s.ShareOfH)):F4}, over amount + part {Median(withAbsorbs.Select(s => s.ShareOfT)):F4}");
        output.WriteLine($"pool left: {poolLeft} hits, {poolLeftWithPart} with a part");
        if (alone.Count + withAbsorbs.Count == 0) return;
        Assert.Equal(DeferredFate.StaggerShare, Median(alone.Select(s => s.Share)), 3);
        Assert.Equal(DeferredFate.StaggerShare, Median(withAbsorbs.Select(s => s.ShareOfH)), 3);
        Assert.Equal(1.0, Median(alone.Select(s => s.Replay)), 3);
        Assert.Equal(2, poolLeftWithPart);
        Assert.Equal((652, 787, 2494), (alone.Count, withAbsorbs.Count, poolLeft));
    }
}
