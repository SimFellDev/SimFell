using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AeonaOwnStaggerLogTests(ITestOutputHelper output)
{
    private readonly record struct StaggerAlone(double Replay, double AmountAlone, double Share);

    private readonly record struct StaggerWithAbsorbs(double Replay, double ShareOfHealthBefore, double ShareOfTotal);

    private readonly record struct StaggerSource(UnitRef Attacker, int HitAbilityId);

    [Fact]
    public async Task Her_Own_Staggered_Part_Is_In_The_Logs_Damage_After_Mitigation()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var alone = new List<StaggerAlone>();
        var withAbsorbs = new List<StaggerWithAbsorbs>();
        var poolLeft = 0;
        var poolLeftWithPart = 0;
        var auraId = LogIds.Effect(DeferredFate.AuraEffectId);
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var ownParts = script.Observations.Absorbed.Where(a => a.Target == playerId && a.Source == playerId && a.AbilityId == auraId)
                    .GroupBy(a => new StaggerSource(a.Attacker, a.HitAbilityId ?? 0)).ToDictionary(g => g.Key, g => g.ToList());
                double OwnPart(LogHitTaken hit)
                {
                    var sum = 0.0;
                    foreach (var id in new[] { hit.AbilityId, hit.AbilityId - LogIds.EffectOffset })
                    {
                        if (!ownParts.TryGetValue(new StaggerSource(hit.Source, id), out var parts)) continue;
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
                    var part = OwnPart(log);
                    if (log.AbsorbLeft is > 0)
                    {
                        poolLeft++;
                        if (part > 0) poolLeftWithPart++;
                        continue;
                    }
                    if (log.AbsorbLeft is not 0 || part <= 0) continue;
                    var engine = pair.EngineAfterMitigation;
                    var absorbs = log.Absorbed - part;
                    if (absorbs <= 1) alone.Add(new StaggerAlone(engine / pair.LogAfterMitigation, engine / log.HealthAmount, part / (log.HealthAmount + part)));
                    else withAbsorbs.Add(new StaggerWithAbsorbs(engine / pair.LogAfterMitigation, part / (log.HealthAmount - absorbs + part), part / (log.HealthAmount + part)));
                }
            }
        }
        static double Median(IEnumerable<double> values) { var sorted = values.Order().ToList(); return sorted.Count == 0 ? double.NaN : sorted[sorted.Count / 2]; }
        output.WriteLine($"Stagger alone: {alone.Count}, engine T over the log's T {Median(alone.Select(s => s.Replay)):F4}, over amount alone "
            + $"{Median(alone.Select(s => s.AmountAlone)):F4}, part over amount + part {Median(alone.Select(s => s.Share)):F4}");
        output.WriteLine($"Stagger with absorbs: {withAbsorbs.Count}, engine T over the log's T {Median(withAbsorbs.Select(s => s.Replay)):F4}, part over H before "
            + $"Stagger {Median(withAbsorbs.Select(s => s.ShareOfHealthBefore)):F4}, over amount + part {Median(withAbsorbs.Select(s => s.ShareOfTotal)):F4}");
        output.WriteLine($"pool left: {poolLeft} hits, {poolLeftWithPart} with a part");
        if (alone.Count + withAbsorbs.Count == 0) return;
        Assert.Equal(DeferredFate.StaggerShare, Median(alone.Select(s => s.Share)), 3);
        Assert.Equal(DeferredFate.StaggerShare, Median(withAbsorbs.Select(s => s.ShareOfHealthBefore)), 3);
        Assert.Equal(1.0, Median(alone.Select(s => s.Replay)), 3);
        Assert.Equal(2, poolLeftWithPart);
        Assert.Equal(652, alone.Count);
        Assert.Equal(787, withAbsorbs.Count);
        Assert.Equal(2494, poolLeft);
    }
}
