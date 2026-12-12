using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AbsorbCritReadingTests(ITestOutputHelper output)
{
    private static double? Half(int _) => 0.5;

    [Fact]
    public void A_Fall_With_No_Crit_Reads_No_Crit()
    {
        var crits = AbsorbCritReading.Read([new(1_001_321, 4894), new(1_002_551, 4894)], 17353, 12458, Half);
        Assert.NotNull(crits);
        Assert.False(crits[1_001_321]);
        Assert.False(crits[1_002_551]);
    }

    [Fact]
    public void A_Fall_Of_A_Quarter_Reads_The_Crit()
    {
        var crits = AbsorbCritReading.Read([new(1, 4000), new(2, 1000)], 10000, 10000 - 4000 * 0.25 - 1000 * 0.5, Half);
        Assert.NotNull(crits);
        Assert.True(crits[1]);
        Assert.False(crits[2]);
    }

    [Fact]
    public void Equal_Parts_With_One_Crit_Leave_Both_Open()
    {
        var crits = AbsorbCritReading.Read([new(1, 2000), new(2, 2000)], 10000, 10000 - 2000 * 0.25 - 2000 * 0.5, Half);
        Assert.NotNull(crits);
        Assert.Empty(crits);
    }

    [Fact]
    public void An_Absorb_With_No_Scaler_Or_No_Fit_Reads_Nothing()
    {
        Assert.Null(AbsorbCritReading.Read([new(1, 2000)], 10000, 9000, _ => null));
        Assert.Null(AbsorbCritReading.Read([new(1, 2000)], 10000, 9700, Half));
    }

    [Theory]
    [InlineData("Helena", 1516, 1443)]
    [InlineData("Xavian", 3494, 3319)]
    [InlineData("Vigour", 322, 307)]
    [InlineData("Sylvie", 797, 781)]
    public async Task The_Exact_Replay_Has_The_Logs_Absorb_Crits(string heroName, int compared, int agree)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var hitsCompared = 0;
        var same = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var hits = new List<AbsorbHit>();
                Dictionary<int, double> parts = new();
                Dictionary<int, AbsorbPool> before = new();
                Dictionary<int, AbsorbPool> Pools(Core.Engine.SimulationContext context) => context.HeroMember.Absorbs
                    .Where(a => a.IsActive(context.CurrentTime) && ReferenceEquals(a.Caster, hero))
                    .GroupBy(a => LogIds.Effect(a.EffectId)).ToDictionary(g => g.Key, g => new AbsorbPool(g.Sum(a => a.Amount), g.First().ConsumptionScaler));
                hero.OnIncomingHit += (_, c) => { before = Pools(c); parts = new(); };
                hero.OnAbsorbed += (absorb, member, amount, c) =>
                {
                    if (ReferenceEquals(member, c.HeroMember)) parts[LogIds.Effect(absorb.EffectId)] = parts.GetValueOrDefault(LogIds.Effect(absorb.EffectId)) + amount;
                };
                hero.OnDamageTaken += (_, _, c) => hits.Add(new AbsorbHit(before, Pools(c).ToDictionary(p => p.Key, p => p.Value.Amount), parts));
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                if (hits.Count != result.HitsTaken.Count) continue;
                var logParts = HealthReplay.PairAbsorbed(script, new ReplayOptions().AbsorbedPairSeconds);
                for (var i = 1; i < hits.Count; i++)
                {
                    var hit = result.HitsTaken[i].Log;
                    var previous = result.HitsTaken[i - 1].Log;
                    if (previous.AbsorbLeft is not > 0 || hit.AbsorbLeft is not > 0 || hits[i].Parts.Count != 1) continue;
                    var id = hits[i].Parts.Keys.First();
                    if (!logParts.TryGetValue(hit, out var logged)) continue;
                    if (logged.Any(a => a.AbilityId != id) || logged.Any(a => a.Source != playerId)) continue;
                    if (script.Observations.Absorbs.Any(a => a.Target == playerId && a.Time > previous.Time - 0.0005 && a.Time < hit.Time + 0.0005)) continue;
                    if (!hits[i].Before.TryGetValue(id, out var pool) || !hits[i].After.TryGetValue(id, out var poolAfter)) continue;
                    var logFactor = (previous.AbsorbLeft.Value - hit.AbsorbLeft.Value) / (logged.Sum(a => a.Amount) * pool.Scaler);
                    var engineFactor = (pool.Amount - poolAfter) / (hits[i].Parts[id] * pool.Scaler);
                    string Kind(double factor) => Math.Abs(factor - 1) < 0.03 ? "1" : Math.Abs(factor - 0.5) < 0.03 ? "0.5" : "other";
                    if (Kind(logFactor) == "other") continue;
                    hitsCompared++;
                    if (Kind(logFactor) == Kind(engineFactor)) same++;
                }
            }
        }
        output.WriteLine($"{heroName}: hits compared {hitsCompared}, the engine's crit the log's {same}");
        if (hitsCompared == 0) return;
        Assert.Equal(compared, hitsCompared);
        Assert.Equal(agree, same);
    }

    private readonly record struct AbsorbPool(double Amount, double Scaler);

    private readonly record struct AbsorbHit(Dictionary<int, AbsorbPool> Before, Dictionary<int, double> After, Dictionary<int, double> Parts);
}
