using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Entropic Burst's stacks (effect 2819, logged as 1002819) against the combat logs, over the Aeona slices of data/fights of
/// the current patch. Each full tick an exact replay pairs with a log tick is read at the log's stack on its enemy then: the
/// <c>stack</c> of the latest <c>applydebuffstack</c> of 1002819 by the Aeona, 1 after an <c>applydebuff</c>, the same after a
/// <c>refreshdebuff</c>. The ticks compared are those where the engine's stack is the log's. Each is the engine's tick at the
/// log's falloff over the log's: the engine's falloff out, and sqrt(5/N) in, N the application lines of 1002819 within 5 ms
/// of the latest one on the enemy (its eruption). Over all of them the median is 0.9964. The enemies of one eruption share
/// its Intellect, DamageScale and falloff, so at each stack the tick over the median of its eruption's ticks, in the
/// eruptions that reach enemies at two stacks or more, has its median within 2% of 1 (0.9966 to 1.0010). Without the fights
/// it does nothing.
/// </summary>
public class EntropicBurstLogTests(ITestOutputHelper output)
{
    private const int BurstLogId = 1_000_000 + EntropicBurst.EffectId;

    // The log lines of one eruption on an enemy, within a few milliseconds of each other.
    private const double EruptionSeconds = 0.005;

    [Fact]
    public async Task Each_Tick_Is_The_Logs_Stack_Count_Times_One_Stack()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var paired = new SortedDictionary<int, int>();
        var compared = new List<double>();
        var eruptions = new Dictionary<(string Fight, long Time), List<(int Stack, double Ratio)>>();
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Aeona", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var events = script.Observations.Auras
                    .Where(a => a.AbilityId == BurstLogId && a.Source.Id == playerId)
                    .OrderBy(a => a.Time).ToList();
                if (events.Count == 0) continue;
                var hero = ReplayDriver.CreateHero(script);
                var burst = hero.Talents.OfType<EntropicBurst>().Single().Burst!;
                // The engine's stacks and falloff on the enemy at each of its ticks.
                var engine = new Dictionary<(long, int, int), (int Stacks, double Falloff)>();
                hero.OnDamageDealt += (in DamageContext d) =>
                {
                    if (d.AbilityId != BurstLogId || d.Target is not { } t || d.SimContext is not { } c) return;
                    engine[(Millis(d.Timestamp.TotalSeconds), t.Id, t.InstanceId)] = (burst.StacksOn(t, c), burst.MultiplierOn(t, c));
                };
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var hit in result.AllHits)
                {
                    if (hit.AbilityId != BurstLogId || hit.Log is not { } log || hit.TickFraction < 1.0 || hit.EngineAmount <= 0
                        || log.UnblockedAmount <= 0) continue;
                    var (stack, count, eruption) = LogStack(events, log.Target, log.Time);
                    if (stack <= 0) continue;
                    paired[stack] = paired.GetValueOrDefault(stack) + 1;
                    if (!engine.TryGetValue((Millis(hit.EngineTime), log.Target.Id, log.Target.Instance), out var e) || e.Stacks != stack
                        || e.Falloff <= 0) continue;
                    double threshold = EntropicBurst.Constants.DotAoeAoeTargetCountDamageThreshold;
                    double logFalloff = count > threshold ? Math.Sqrt(threshold / count) : 1.0;
                    double ratio = hit.EngineAmount / e.Falloff * logFalloff / log.UnblockedAmount;
                    compared.Add(ratio);
                    var key = ($"{reportCode}#{fightId}", Millis(eruption) / 10);
                    if (!eruptions.TryGetValue(key, out var ticks)) eruptions[key] = ticks = [];
                    ticks.Add((stack, ratio));
                }
            }
        }
        if (compared.Count == 0) return;

        var atStack = new SortedDictionary<int, int>();
        var relative = new SortedDictionary<int, List<double>>();
        foreach (var ticks in eruptions.Values)
        {
            foreach (var (stack, _) in ticks) atStack[stack] = atStack.GetValueOrDefault(stack) + 1;
            if (ticks.Select(t => t.Stack).Distinct().Count() < 2) continue;
            double median = Median(ticks.Select(t => t.Ratio).ToList());
            foreach (var (stack, ratio) in ticks)
            {
                if (!relative.TryGetValue(stack, out var list)) relative[stack] = list = [];
                list.Add(ratio / median);
            }
        }
        var rows = paired.Select(p => (Stack: p.Key, Paired: p.Value, AtEngineStack: atStack.GetValueOrDefault(p.Key),
            Mixed: relative.GetValueOrDefault(p.Key)?.Count ?? 0, Median: relative.TryGetValue(p.Key, out var r) ? Median(r) : 0.0)).ToList();
        double overall = Median(compared);
        output.WriteLine($"ticks at the engine's stack {compared.Count}, engine at the log's falloff / log median {overall:F4}");
        foreach (var (stack, all, same, mixed, median) in rows)
        {
            output.WriteLine($"stack {stack}: {all} paired ticks, {same} at the engine's stack, {mixed} in eruptions of two stacks or more, over the eruption's median {median:F4}");
        }
        Assert.InRange(overall, 0.98, 1.02);
        Assert.All(rows, row => Assert.InRange(row.Median, 0.98, 1.02));
        // Stack, paired ticks, ticks at the engine's stack, those in eruptions of two stacks or more.
        // With the eruption's enemies from the replay's nearest group of 1002819 hits, the engine's stack was the log's on
        // 44,127 ticks (24,450 of 24,990 at stack 1, 271 of 385 at stack 9); with them from the log's application lines
        // (LoggedApplications), on 49,761.
        Assert.Equal(49761, compared.Count);
        Assert.Equal(
        [
            (1, 25666, 25302, 2159), (2, 12265, 11835, 3915), (3, 5428, 5252, 2757), (4, 2482, 2230, 1268), (5, 1900, 1717, 1134),
            (6, 1214, 1063, 642), (7, 814, 655, 488), (8, 604, 472, 392), (9, 386, 386, 274), (10, 849, 849, 669),
        ], rows.Select(row => (row.Stack, row.Paired, row.AtEngineStack, row.Mixed)).ToArray());
    }

    private static long Millis(double seconds) => (long)Math.Round(seconds * 1000);

    // The log's stack of 1002819 on the enemy at the hit (0 when the burst is off it), the application lines of its latest
    // eruption and that eruption's time.
    private static (int Stack, int Count, double Eruption) LogStack(List<LogAura> events, UnitRef target, double time)
    {
        int stack = 0;
        LogAura? applied = null;
        foreach (var e in events)
        {
            if (e.Time > time) break;
            if (e.Target != target) continue;
            stack = e.Type switch
            {
                "applydebuff" => 1,
                "applydebuffstack" => e.Stack ?? stack + 1,
                "removedebuffstack" => e.Stack ?? stack - 1,
                "removedebuff" => 0,
                _ => stack,
            };
            if (IsApplication(e)) applied = e;
        }
        int count = applied == null ? 0 : events.Count(e => IsApplication(e) && Math.Abs(e.Time - applied.Time) <= EruptionSeconds);
        return (stack, count, applied?.Time ?? 0.0);
    }

    private static bool IsApplication(LogAura e) => e.Type is "applydebuff" or "applydebuffstack" or "refreshdebuff";

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }
}
