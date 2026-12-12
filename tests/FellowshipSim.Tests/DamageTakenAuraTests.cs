using System.Globalization;
using System.Text;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class DamageTakenAuraTests(ITestOutputHelper output)
{
    private sealed record Hit(string Fight, double Time, int AbilityId, string AbilityName, string School, bool Crit, double Log, double Engine,
        HashSet<int> Auras, string Flags = "", bool ByLogRule = false, double Unmitigated = 0, double LogMitigated = 0, double Armor = 0, double EngineArmor = 0);

    private sealed record AuraInfo(int Id, string Name, string Source);

    private readonly record struct AuraSourceKey(int AbilityId, int SourceId);

    private readonly record struct AuraInterval(double From, double To);

    private readonly record struct AuraEffectRow(double Effect, string Line);

    private readonly record struct FightAbilityKey(string Fight, int AbilityId);

    private readonly record struct AuraEvent(double Time, LogAuraType Type, int AbilityId, string AbilityName, UnitRef? Source);

    [Fact]
    public async Task Auras_At_The_Hits_Taken()
    {
        if (Environment.GetEnvironmentVariable("DTAURA_HERO") is not { Length: > 0 } hero)
        {
            output.WriteLine("DTAURA_HERO is not set; nothing to measure.");
            return;
        }
        var label = Environment.GetEnvironmentVariable("DTAURA_LABEL") ?? "auras";
        var minimum = int.TryParse(Environment.GetEnvironmentVariable("DTAURA_MIN_HITS"), out var configuredMinimum) ? configuredMinimum : 200;
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var hits = new List<Hit>();
        var auraInfo = new Dictionary<int, AuraInfo>();
        var fightLines = new StringBuilder();

        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var fight = $"{reportCode}#{fightId}";

                var names = new Dictionary<int, string>();
                foreach (var command in script.Commands.Where(c => c.Kind == CommandKind.EnemyArise && c.Enemy != null && c.Name != null)) names[command.Enemy!.Id] = command.Name!;
                string SourceOf(UnitRef? source)
                {
                    if (source == null || source.Id < 0) return "environment";
                    if (source.Id == player.Id) return $"hero {player.Name} ({player.Hero})";
                    if (script.Players.TryGetValue(source.Id.ToString(CultureInfo.InvariantCulture), out var member)) return $"player {member.Name} ({member.Hero})";
                    return names.TryGetValue(source.Id, out var enemyName) ? $"enemy {enemyName}" : $"actor {source.Id}";
                }

                var events = script.Commands.Where(c => c.Kind == CommandKind.ExternalAura && c.Target?.Id == player.Id)
                    .Select(c => new AuraEvent(c.Time, c.AuraEventType, c.AbilityId, c.AbilityName, c.Source))
                    .Concat(script.Observations.Auras.Where(a => a.Target.Id == player.Id)
                        .Select(a => new AuraEvent(a.Time, a.Type, a.AbilityId, a.AbilityName, a.Source)))
                    .OrderBy(e => e.Time).ToList();
                var fightSources = new Dictionary<int, string>();
                foreach (var auraEvent in events) fightSources.TryAdd(auraEvent.AbilityId, SourceOf(auraEvent.Source));
                var starts = new Dictionary<AuraSourceKey, double>();
                var intervals = new Dictionary<int, List<AuraInterval>>();
                var seen = new HashSet<AuraSourceKey>();
                foreach (var auraEvent in events)
                {
                    var key = new AuraSourceKey(auraEvent.AbilityId, auraEvent.Source?.Id ?? -1);
                    if (!auraInfo.ContainsKey(auraEvent.AbilityId)) auraInfo[auraEvent.AbilityId] = new AuraInfo(auraEvent.AbilityId, auraEvent.AbilityName, GenericSource(SourceOf(auraEvent.Source)));
                    var end = auraEvent.Type is LogAuraType.RemoveBuff or LogAuraType.RemoveDebuff;
                    if (end)
                    {
                        var from = starts.Remove(key, out var start) ? start : seen.Contains(key) ? double.NaN : 0.0;
                        if (!double.IsNaN(from)) Interval(intervals, auraEvent.AbilityId).Add(new AuraInterval(from, auraEvent.Time));
                    }
                    else if (!starts.ContainsKey(key)) starts[key] = auraEvent.Time;
                    seen.Add(key);
                }
                foreach (var (key, start) in starts) Interval(intervals, key.AbilityId).Add(new AuraInterval(start, double.PositiveInfinity));

                var fightHits = new List<Hit>();
                foreach (var hitTaken in result.HitsTaken.Where(p => p.Log.SumHolds && p.Engine.Outcome is not (Core.Domain.IncomingHitOutcome.Miss
                             or Core.Domain.IncomingHitOutcome.Dodge or Core.Domain.IncomingHitOutcome.Parry)))
                {
                    var time = hitTaken.Log.Time;
                    var on = intervals.Where(kv => kv.Value.Any(i => i.From <= time && time <= i.To)).Select(kv => kv.Key).ToHashSet();
                    fightHits.Add(new Hit(fight, time, hitTaken.Log.AbilityId, hitTaken.Log.AbilityName, hitTaken.School.ToString(),
                        hitTaken.Engine.Outcome == Core.Domain.IncomingHitOutcome.Crit, hitTaken.LogAfterMitigation, hitTaken.EngineAfterMitigation, on,
                        ((int)hitTaken.Flags).ToString(CultureInfo.InvariantCulture), hitTaken.ByLogRule, hitTaken.Log.Unmitigated, hitTaken.Log.Unmitigated - hitTaken.LogAfterMitigation,
                        script.Players.GetValueOrDefault(player.Id.ToString(CultureInfo.InvariantCulture))?.Armor ?? 0, hitTaken.Armor));
                }
                hits.AddRange(fightHits);

                var logSum = fightHits.Sum(h => h.Log);
                var engineSum = fightHits.Sum(h => h.Engine);
                fightLines.AppendLine($"{fight} {script.FightName} ({result.PlayerName}): engine {engineSum:N0} log {logSum:N0} ratio {Ratio(engineSum, logSum):F3}, {fightHits.Count} hits");
                var healers = script.Players.Where(kv => kv.Key != player.Id.ToString(CultureInfo.InvariantCulture)).Select(kv => $"{kv.Value.Name} ({kv.Value.Hero})");
                fightLines.AppendLine($"  party: {string.Join(", ", healers)}");
                foreach (var school in fightHits.GroupBy(h => h.School))
                    fightLines.AppendLine($"  {school.Key}: {school.Count()} hits, ratio {Ratio(school.Sum(h => h.Engine), school.Sum(h => h.Log)):F3}");
                foreach (var auraGroup in fightHits.SelectMany(h => h.Auras).GroupBy(a => a).OrderByDescending(g => g.Count()))
                {
                    var share = (double)auraGroup.Count() / fightHits.Count;
                    if (share < 0.01) continue;
                    var info = auraInfo[auraGroup.Key];
                    var with = fightHits.Where(h => h.Auras.Contains(auraGroup.Key)).ToList();
                    var source = fightSources.GetValueOrDefault(auraGroup.Key, info.Source);
                    fightLines.AppendLine($"  {auraGroup.Key,-9} {info.Name.PadRight(32)[..32]} {source.PadRight(40)[..40]} {share,6:P1}  ratio with {Ratio(with.Sum(h => h.Engine), with.Sum(h => h.Log)):F3}");
                }
            }
        }
        if (hits.Count == 0)
        {
            output.WriteLine($"No {hero} fight.");
            return;
        }

        var builder = new StringBuilder();
        builder.AppendLine($"{hero}: {hits.Select(h => h.Fight).Distinct().Count()} fights, {hits.Count} compared hits, engine {hits.Sum(h => h.Engine):N0} log {hits.Sum(h => h.Log):N0} ratio {Ratio(hits.Sum(h => h.Engine), hits.Sum(h => h.Log)):F3}");
        foreach (var school in hits.GroupBy(h => h.School)) builder.AppendLine($"  {school.Key}: {school.Count()} hits, ratio {Ratio(school.Sum(h => h.Engine), school.Sum(h => h.Log)):F3}");
        builder.AppendLine();
        builder.AppendLine("each aura on 200 compared hits or more: effect = Σ E(with) ÷ Σ L(with) × r(without), over the fight and ability cells with hits of both; largest effect first");
        builder.AppendLine("id        aura                             source                                    hits with  cells  hits in cells  effect   ratio with  ratio without");
        var rows = new List<AuraEffectRow>();
        foreach (var id in hits.SelectMany(h => h.Auras).Distinct())
        {
            var count = hits.Count(h => h.Auras.Contains(id));
            if (count < minimum) continue;
            var engineWith = 0.0;
            var expected = 0.0;
            var cells = 0;
            var inCells = 0;
            foreach (var cell in hits.GroupBy(h => new FightAbilityKey(h.Fight, h.AbilityId)))
            {
                var with = cell.Where(h => h.Auras.Contains(id)).ToList();
                var without = cell.Where(h => !h.Auras.Contains(id)).ToList();
                var logWithout = without.Sum(h => h.Log);
                if (with.Count == 0 || without.Count == 0 || logWithout <= 0) continue;
                var ratio = without.Sum(h => h.Engine) / logWithout;
                engineWith += with.Sum(h => h.Engine);
                expected += with.Sum(h => h.Log) * ratio;
                cells++;
                inCells += with.Count;
            }
            var all = hits.Where(h => h.Auras.Contains(id)).ToList();
            var rest = hits.Where(h => !h.Auras.Contains(id)).ToList();
            var effect = expected > 0 ? engineWith / expected : double.NaN;
            var info = auraInfo[id];
            rows.Add(new AuraEffectRow(effect, $"{id,-9} {info.Name.PadRight(32)[..32]} {info.Source.PadRight(40)[..40]}  {count,9}  {cells,5}  {inCells,13}  {effect,6:F3}  {Ratio(all.Sum(h => h.Engine), all.Sum(h => h.Log)),10:F3}  {Ratio(rest.Sum(h => h.Engine), rest.Sum(h => h.Log)),13:F3}"));
        }
        foreach (var (_, line) in rows.OrderByDescending(r => double.IsNaN(r.Effect) ? 0 : Math.Abs(Math.Log(r.Effect)))) builder.AppendLine(line);
        builder.AppendLine();
        builder.AppendLine("by fight:");
        builder.Append(fightLines);

        var folder = Path.Combine(library.DataDirectory, "research", "tank-healer",
            Environment.GetEnvironmentVariable("DTAURA_FOLDER") is { Length: > 0 } configuredFolder ? configuredFolder : "damage-taken-terms");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{hero}-{label}.txt"), builder.ToString());
        var tsv = new StringBuilder("fight\tt\tability\tname\tschool\tflags\tbylogrule\tcrit\tunmitigated\tarmor\tenginearmor\tlog\tengine\tauras\n");
        foreach (var hit in hits)
        {
            tsv.Append(CultureInfo.InvariantCulture, $"{hit.Fight}\t{hit.Time:F3}\t{hit.AbilityId}\t{hit.AbilityName}\t{hit.School}\t{hit.Flags}\t{(hit.ByLogRule ? 1 : 0)}\t{(hit.Crit ? 1 : 0)}\t{hit.Unmitigated:F0}\t{hit.Armor:F0}\t{hit.EngineArmor:F1}\t{hit.Log:F1}\t{hit.Engine:F1}\t{string.Join(';', hit.Auras.Order())}\n");
        }
        File.WriteAllText(Path.Combine(folder, $"{hero}-{label}.tsv"), tsv.ToString());
        output.WriteLine(builder.ToString());
    }

    private static List<AuraInterval> Interval(Dictionary<int, List<AuraInterval>> intervals, int id)
    {
        if (!intervals.TryGetValue(id, out var list)) intervals[id] = list = new();
        return list;
    }

    private static double Ratio(double numerator, double denominator) => denominator == 0 ? 0 : numerator / denominator;

    private static string GenericSource(string source) => source.StartsWith("hero ", StringComparison.Ordinal) ? "hero"
        : source.StartsWith("player ", StringComparison.Ordinal) ? "player " + source[source.LastIndexOf('(')..]
        : source;
}
