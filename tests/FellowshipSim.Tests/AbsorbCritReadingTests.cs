using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// <see cref="AbsorbCritReading"/> on its own, and the exact replay's absorb crits against the log's over the downloaded fights:
/// a hit with one absorb of the hero's alone in it, the log's pool left above 0 after it and after the hit before, and no
/// absorb event on the hero between the two. Its pool fall over part × scaler is 1 or 0.5, in the log (the pool before less
/// the pool after) and in the engine (its absorb's amount before and after the hit). A hit whose log fall is neither is out
/// of the count. With the crit on dice, about half the hits agreed (Helena's Barrier and The Dragon's Embrace 678 of 1,230
/// in the diagnostic of data/research/tank-healer/hit-absorbs/Helena-split2.txt).
/// </summary>
public class AbsorbCritReadingTests(ITestOutputHelper output)
{
    private static double? Half(int _) => 0.5;

    [Fact]
    public void A_Fall_With_No_Crit_Reads_No_Crit()
    {
        // 1cAfr4DvZKzMqV76 fight 10 at 20,478,621 ms, player 107: Luminous Barrier 4,894 and Solar Shield 4,894, both scaler
        // 0.5; the pool falls from 17,353 to 12,458.
        var crits = AbsorbCritReading.Read([(1_001_321, 4894), (1_002_551, 4894)], 17353, 12458, Half);
        Assert.NotNull(crits);
        Assert.False(crits[1_001_321]);
        Assert.False(crits[1_002_551]);
    }

    [Fact]
    public void A_Fall_Of_A_Quarter_Reads_The_Crit()
    {
        var crits = AbsorbCritReading.Read([(1, 4000), (2, 1000)], 10000, 10000 - 4000 * 0.25 - 1000 * 0.5, Half);
        Assert.NotNull(crits);
        Assert.True(crits[1]);
        Assert.False(crits[2]);
    }

    [Fact]
    public void Equal_Parts_With_One_Crit_Leave_Both_Open()
    {
        var crits = AbsorbCritReading.Read([(1, 2000), (2, 2000)], 10000, 10000 - 2000 * 0.25 - 2000 * 0.5, Half);
        Assert.NotNull(crits);
        Assert.Empty(crits);
    }

    [Fact]
    public void An_Absorb_With_No_Scaler_Or_No_Fit_Reads_Nothing()
    {
        Assert.Null(AbsorbCritReading.Read([(1, 2000)], 10000, 9000, _ => null));
        Assert.Null(AbsorbCritReading.Read([(1, 2000)], 10000, 9700, Half));
    }

    [Theory]
    [InlineData("Helena", 1128, 1070)]
    [InlineData("Xavian", 2334, 2293)]
    [InlineData("Vigour", 284, 271)]
    [InlineData("Sylvie", 802, 780)]
    public async Task The_Exact_Replay_Has_The_Logs_Absorb_Crits(string heroName, int compared, int agree)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int n = 0, same = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var hits = new List<(Dictionary<int, (double Amount, double Scaler)> Before, Dictionary<int, double> After, Dictionary<int, double> Parts)>();
                Dictionary<int, double> parts = new();
                Dictionary<int, (double, double)> before = new();
                Dictionary<int, (double Amount, double Scaler)> Pools(Core.Engine.SimulationContext c) => c.HeroMember.Absorbs
                    .Where(a => a.IsActive(c.CurrentTime) && ReferenceEquals(a.Caster, hero))
                    .GroupBy(a => LogIds.Effect(a.EffectId)).ToDictionary(g => g.Key, g => (g.Sum(a => a.Amount), g.First().ConsumptionScaler));
                hero.OnIncomingHit += (_, c) => { before = Pools(c); parts = new(); };
                hero.OnAbsorbed += (absorb, member, amount, c) =>
                {
                    if (ReferenceEquals(member, c.HeroMember)) parts[LogIds.Effect(absorb.EffectId)] = parts.GetValueOrDefault(LogIds.Effect(absorb.EffectId)) + amount;
                };
                hero.OnDamageTaken += (_, _, c) => hits.Add((before, Pools(c).ToDictionary(p => p.Key, p => p.Value.Amount), parts));
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                if (hits.Count != result.HitsTaken.Count) continue;
                var logParts = script.Observations.Absorbed.Where(a => a.Target == playerId).ToLookup(a => Math.Round(a.Time, 3));
                for (int i = 1; i < hits.Count; i++)
                {
                    var hit = result.HitsTaken[i].Log;
                    var previous = result.HitsTaken[i - 1].Log;
                    if (previous.AbsorbLeft is not > 0 || hit.AbsorbLeft is not > 0 || hits[i].Parts.Count != 1) continue;
                    int id = hits[i].Parts.Keys.First();
                    var logged = logParts[Math.Round(hit.Time, 3)].Where(a => a.Attacker == hit.Source).ToList();
                    if (logged.Count == 0 || logged.Any(a => a.AbilityId != id) || logged.Any(a => a.Source != playerId)) continue;
                    if (script.Observations.Absorbs.Any(a => a.Target == playerId && a.Time > previous.Time - 0.0005 && a.Time < hit.Time + 0.0005)) continue;
                    if (!hits[i].Before.TryGetValue(id, out var pool) || !hits[i].After.TryGetValue(id, out double poolAfter)) continue;
                    double logFactor = (previous.AbsorbLeft.Value - hit.AbsorbLeft.Value) / (logged.Sum(a => a.Amount) * pool.Scaler);
                    double engineFactor = (pool.Amount - poolAfter) / (hits[i].Parts[id] * pool.Scaler);
                    string Kind(double f) => Math.Abs(f - 1) < 0.03 ? "1" : Math.Abs(f - 0.5) < 0.03 ? "0.5" : "other";
                    if (Kind(logFactor) == "other") continue;
                    n++;
                    if (Kind(logFactor) == Kind(engineFactor)) same++;
                }
            }
        }
        output.WriteLine($"{heroName}: hits compared {n}, the engine's crit the log's {same}");
        if (n == 0) return;
        Assert.Equal(compared, n);
        Assert.Equal(agree, same);
    }
}
