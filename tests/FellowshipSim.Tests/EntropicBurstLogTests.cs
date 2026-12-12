using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class EntropicBurstLogTests(ITestOutputHelper output)
{
    private const int BurstLogId = 1_000_000 + EntropicBurst.EffectId;

    private const double EruptionSeconds = 0.005;

    private readonly record struct EruptionKey(string Fight, long Time);

    private readonly record struct EruptionTick(int Stack, double Ratio);

    private readonly record struct BurstTargetKey(long Millis, int Id, int InstanceId);

    private readonly record struct BurstState(int Stacks, double Falloff);

    private readonly record struct StackRow(int Stack, int Paired, int AtEngineStack, int Mixed, double Median);

    private readonly record struct StackTally(int Stack, int Paired, int AtEngineStack, int Mixed);

    private readonly record struct LogStackState(int Stack, int Count, double Eruption);

    [Fact]
    public async Task Each_Tick_Is_The_Logs_Stack_Count_Times_One_Stack()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var paired = new SortedDictionary<int, int>();
        var compared = new List<double>();
        var eruptions = new Dictionary<EruptionKey, List<EruptionTick>>();
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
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
                var engine = new Dictionary<BurstTargetKey, BurstState>();
                hero.OnDamageDealt += (in DamageContext d) =>
                {
                    if (d.AbilityId != BurstLogId || d.Target is not { } target || d.SimContext is not { } context) return;
                    engine[new BurstTargetKey(Millis(d.Timestamp.TotalSeconds), target.Id, target.InstanceId)] = new BurstState(burst.StacksOn(target, context), burst.MultiplierOn(target, context));
                };
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var hit in result.AllHits)
                {
                    if (hit.AbilityId != BurstLogId || hit.Log is not { } log || hit.TickFraction < 1.0 || hit.EngineAmount <= 0
                        || log.UnblockedAmount <= 0) continue;
                    var (stack, count, eruption) = LogStack(events, log.Target, log.Time);
                    if (stack <= 0) continue;
                    paired[stack] = paired.GetValueOrDefault(stack) + 1;
                    if (!engine.TryGetValue(new BurstTargetKey(Millis(hit.EngineTime), log.Target.Id, log.Target.Instance), out var burstState) || burstState.Stacks != stack
                        || burstState.Falloff <= 0) continue;
                    double threshold = EntropicBurst.Constants.DotAoeAoeTargetCountDamageThreshold;
                    var logFalloff = count > threshold ? Math.Sqrt(threshold / count) : 1.0;
                    var ratio = hit.EngineAmount / burstState.Falloff * logFalloff / log.UnblockedAmount;
                    compared.Add(ratio);
                    var key = new EruptionKey($"{reportCode}#{fightId}", Millis(eruption) / 10);
                    if (!eruptions.TryGetValue(key, out var ticks)) eruptions[key] = ticks = [];
                    ticks.Add(new EruptionTick(stack, ratio));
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
            var median = Median(ticks.Select(t => t.Ratio).ToList());
            foreach (var (stack, ratio) in ticks)
            {
                if (!relative.TryGetValue(stack, out var list)) relative[stack] = list = [];
                list.Add(ratio / median);
            }
        }
        var rows = paired.Select(p => new StackRow(p.Key, p.Value, atStack.GetValueOrDefault(p.Key),
            relative.GetValueOrDefault(p.Key)?.Count ?? 0, relative.TryGetValue(p.Key, out var relativeRatios) ? Median(relativeRatios) : 0.0)).ToList();
        var overall = Median(compared);
        output.WriteLine($"ticks at the engine's stack {compared.Count}, engine at the log's falloff / log median {overall:F4}");
        foreach (var (stack, all, same, mixed, median) in rows)
        {
            output.WriteLine($"stack {stack}: {all} paired ticks, {same} at the engine's stack, {mixed} in eruptions of two stacks or more, over the eruption's median {median:F4}");
        }
        Assert.InRange(overall, 0.98, 1.02);
        Assert.All(rows, row => Assert.InRange(row.Median, 0.98, 1.02));
        Assert.Equal(49634, compared.Count);
        Assert.Equal(
        [
            new StackTally(1, 25605, 25245, 2159), new StackTally(2, 12265, 11764, 3915), new StackTally(3, 5428, 5252, 2757), new StackTally(4, 2483, 2231, 1268), new StackTally(5, 1900, 1717, 1134),
            new StackTally(6, 1214, 1063, 642), new StackTally(7, 814, 655, 488), new StackTally(8, 604, 472, 392), new StackTally(9, 386, 386, 274), new StackTally(10, 849, 849, 669),
        ], rows.Select(row => new StackTally(row.Stack, row.Paired, row.AtEngineStack, row.Mixed)).ToArray());
    }

    private static long Millis(double seconds) => (long)Math.Round(seconds * 1000);

    private static LogStackState LogStack(List<LogAura> events, UnitRef target, double time)
    {
        var stack = 0;
        LogAura? applied = null;
        foreach (var auraEvent in events)
        {
            if (auraEvent.Time > time) break;
            if (auraEvent.Target != target) continue;
            stack = auraEvent.Type switch
            {
                LogAuraType.ApplyDebuff => 1,
                LogAuraType.ApplyDebuffStack => auraEvent.Stack ?? stack + 1,
                LogAuraType.RemoveDebuffStack => auraEvent.Stack ?? stack - 1,
                LogAuraType.RemoveDebuff => 0,
                _ => stack,
            };
            if (IsApplication(auraEvent)) applied = auraEvent;
        }
        var count = applied == null ? 0 : events.Count(e => IsApplication(e) && Math.Abs(e.Time - applied.Time) <= EruptionSeconds);
        return new LogStackState(stack, count, applied?.Time ?? 0.0);
    }

    private static bool IsApplication(LogAura auraEvent) => auraEvent.Type is LogAuraType.ApplyDebuff or LogAuraType.ApplyDebuffStack or LogAuraType.RefreshDebuff;

    private static double Median(List<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }
}
