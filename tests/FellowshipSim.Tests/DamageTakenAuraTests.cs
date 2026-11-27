using System.Globalization;
using System.Text;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The auras on one hero at the hits it takes in exact replay, against the engine's damage after mitigation over the log's
/// T (<see cref="HitTakenPair"/>), over every downloaded fight of the patch the engine models. DTAURA_HERO names the hero;
/// without it the test does nothing. For each fight: the ratio and each aura on the hero by log ID, name and source with
/// its share of the compared hits. For each aura on 200 compared hits or more: within each fight and ability, the engine
/// over log ratio of the hits with the aura over that of the hits without it, combined as Σ E(with) ÷ Σ L(with) × r(without).
/// The result is data/research/tank-healer/damage-taken-terms/&lt;Hero&gt;-&lt;label&gt;.txt (DTAURA_LABEL, default
/// "auras"; DTAURA_FOLDER names another folder under data/research/tank-healer) and a .tsv of the hits, with the
/// combatantinfo's Armor and the engine's Armor at each hit.
/// </summary>
public class DamageTakenAuraTests(ITestOutputHelper output)
{
    private sealed record Hit(string Fight, double Time, int AbilityId, string AbilityName, string School, bool Crit, double Log, double Engine,
        HashSet<int> Auras, string Flags = "", bool ByLogRule = false, double Unmitigated = 0, double LogMitigated = 0, double Armor = 0, double EngineArmor = 0);

    private sealed record AuraInfo(int Id, string Name, string Source);

    [Fact]
    public async Task Auras_At_The_Hits_Taken()
    {
        if (Environment.GetEnvironmentVariable("DTAURA_HERO") is not { Length: > 0 } hero)
        {
            output.WriteLine("DTAURA_HERO is not set; nothing to measure.");
            return;
        }
        string label = Environment.GetEnvironmentVariable("DTAURA_LABEL") ?? "auras";
        int minimum = int.TryParse(Environment.GetEnvironmentVariable("DTAURA_MIN_HITS"), out int m) ? m : 200;
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var hits = new List<Hit>();
        var auraInfo = new Dictionary<int, AuraInfo>();
        var fightLines = new StringBuilder();

        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                string fight = $"{reportCode}#{fightId}";

                var names = new Dictionary<int, string>();
                foreach (var c in script.Commands.Where(c => c.Kind == CommandKind.EnemyArise && c.Enemy != null && c.Name != null)) names[c.Enemy!.Id] = c.Name!;
                string SourceOf(UnitRef? source)
                {
                    if (source == null || source.Id < 0) return "environment";
                    if (source.Id == player.Id) return $"hero {player.Name} ({player.Hero})";
                    if (script.Players.TryGetValue(source.Id.ToString(CultureInfo.InvariantCulture), out var p)) return $"player {p.Name} ({p.Hero})";
                    return names.TryGetValue(source.Id, out var n) ? $"enemy {n}" : $"actor {source.Id}";
                }

                // Every aura event on the player: the others' (external_aura commands) and the player's own (observations).
                var events = script.Commands.Where(c => c.Kind == CommandKind.ExternalAura && c.Target?.Id == player.Id)
                    .Select(c => (c.Time, Type: c.AuraEventType ?? "", c.AbilityId, c.AbilityName, Source: c.Source))
                    .Concat(script.Observations.Auras.Where(a => a.Target.Id == player.Id)
                        .Select(a => (a.Time, a.Type, a.AbilityId, a.AbilityName, Source: (UnitRef?)a.Source)))
                    .OrderBy(e => e.Time).ToList();
                var fightSources = new Dictionary<int, string>();
                foreach (var e in events) fightSources.TryAdd(e.AbilityId, SourceOf(e.Source));
                var starts = new Dictionary<(int Id, int Source), double>();
                var intervals = new Dictionary<int, List<(double From, double To)>>();
                var seen = new HashSet<(int, int)>();
                foreach (var e in events)
                {
                    var key = (e.AbilityId, e.Source?.Id ?? -1);
                    if (!auraInfo.ContainsKey(e.AbilityId)) auraInfo[e.AbilityId] = new AuraInfo(e.AbilityId, e.AbilityName, GenericSource(SourceOf(e.Source)));
                    bool end = e.Type is "removebuff" or "removedebuff";
                    if (end)
                    {
                        double from = starts.Remove(key, out double s) ? s : seen.Contains(key) ? double.NaN : 0.0;
                        if (!double.IsNaN(from)) Interval(intervals, e.AbilityId).Add((from, e.Time));
                    }
                    else if (!starts.ContainsKey(key)) starts[key] = e.Time;
                    seen.Add(key);
                }
                foreach (var (key, s) in starts) Interval(intervals, key.Id).Add((s, double.PositiveInfinity));

                var fightHits = new List<Hit>();
                foreach (var p in result.HitsTaken.Where(p => p.Log.SumHolds && p.Engine.Outcome is not (Core.Domain.IncomingHitOutcome.Miss
                             or Core.Domain.IncomingHitOutcome.Dodge or Core.Domain.IncomingHitOutcome.Parry)))
                {
                    double t = p.Log.Time;
                    var on = intervals.Where(kv => kv.Value.Any(i => i.From <= t && t <= i.To)).Select(kv => kv.Key).ToHashSet();
                    fightHits.Add(new Hit(fight, t, p.Log.AbilityId, p.Log.AbilityName, p.School.ToString(),
                        p.Engine.Outcome == Core.Domain.IncomingHitOutcome.Crit, p.LogAfterMitigation, p.EngineAfterMitigation, on,
                        ((int)p.Flags).ToString(CultureInfo.InvariantCulture), p.ByLogRule, p.Log.Unmitigated, p.Log.Unmitigated - p.LogAfterMitigation,
                        script.Players.GetValueOrDefault(player.Id.ToString(CultureInfo.InvariantCulture))?.Armor ?? 0, p.Armor));
                }
                hits.AddRange(fightHits);

                double logSum = fightHits.Sum(h => h.Log), engineSum = fightHits.Sum(h => h.Engine);
                fightLines.AppendLine($"{fight} {script.FightName} ({result.PlayerName}): engine {engineSum:N0} log {logSum:N0} ratio {Ratio(engineSum, logSum):F3}, {fightHits.Count} hits");
                var healers = script.Players.Where(kv => kv.Key != player.Id.ToString(CultureInfo.InvariantCulture)).Select(kv => $"{kv.Value.Name} ({kv.Value.Hero})");
                fightLines.AppendLine($"  party: {string.Join(", ", healers)}");
                foreach (var school in fightHits.GroupBy(h => h.School))
                    fightLines.AppendLine($"  {school.Key}: {school.Count()} hits, ratio {Ratio(school.Sum(h => h.Engine), school.Sum(h => h.Log)):F3}");
                foreach (var g in fightHits.SelectMany(h => h.Auras).GroupBy(a => a).OrderByDescending(g => g.Count()))
                {
                    double share = (double)g.Count() / fightHits.Count;
                    if (share < 0.01) continue;
                    var info = auraInfo[g.Key];
                    var with = fightHits.Where(h => h.Auras.Contains(g.Key)).ToList();
                    string source = fightSources.GetValueOrDefault(g.Key, info.Source);
                    fightLines.AppendLine($"  {g.Key,-9} {info.Name.PadRight(32)[..32]} {source.PadRight(40)[..40]} {share,6:P1}  ratio with {Ratio(with.Sum(h => h.Engine), with.Sum(h => h.Log)):F3}");
                }
            }
        }
        if (hits.Count == 0)
        {
            output.WriteLine($"No {hero} fight.");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"{hero}: {hits.Select(h => h.Fight).Distinct().Count()} fights, {hits.Count} compared hits, engine {hits.Sum(h => h.Engine):N0} log {hits.Sum(h => h.Log):N0} ratio {Ratio(hits.Sum(h => h.Engine), hits.Sum(h => h.Log)):F3}");
        foreach (var school in hits.GroupBy(h => h.School)) sb.AppendLine($"  {school.Key}: {school.Count()} hits, ratio {Ratio(school.Sum(h => h.Engine), school.Sum(h => h.Log)):F3}");
        sb.AppendLine();
        sb.AppendLine("each aura on 200 compared hits or more: effect = Σ E(with) ÷ Σ L(with) × r(without), over the fight and ability cells with hits of both; largest effect first");
        sb.AppendLine("id        aura                             source                                    hits with  cells  hits in cells  effect   ratio with  ratio without");
        var rows = new List<(double Effect, string Line)>();
        foreach (var id in hits.SelectMany(h => h.Auras).Distinct())
        {
            int count = hits.Count(h => h.Auras.Contains(id));
            if (count < minimum) continue;
            double engineWith = 0, expected = 0;
            int cells = 0, inCells = 0;
            foreach (var cell in hits.GroupBy(h => (h.Fight, h.AbilityId)))
            {
                var with = cell.Where(h => h.Auras.Contains(id)).ToList();
                var without = cell.Where(h => !h.Auras.Contains(id)).ToList();
                double lw = without.Sum(h => h.Log);
                if (with.Count == 0 || without.Count == 0 || lw <= 0) continue;
                double r = without.Sum(h => h.Engine) / lw;
                engineWith += with.Sum(h => h.Engine);
                expected += with.Sum(h => h.Log) * r;
                cells++;
                inCells += with.Count;
            }
            var all = hits.Where(h => h.Auras.Contains(id)).ToList();
            var rest = hits.Where(h => !h.Auras.Contains(id)).ToList();
            double effect = expected > 0 ? engineWith / expected : double.NaN;
            var info = auraInfo[id];
            rows.Add((effect, $"{id,-9} {info.Name.PadRight(32)[..32]} {info.Source.PadRight(40)[..40]}  {count,9}  {cells,5}  {inCells,13}  {effect,6:F3}  {Ratio(all.Sum(h => h.Engine), all.Sum(h => h.Log)),10:F3}  {Ratio(rest.Sum(h => h.Engine), rest.Sum(h => h.Log)),13:F3}"));
        }
        foreach (var (_, line) in rows.OrderByDescending(r => double.IsNaN(r.Effect) ? 0 : Math.Abs(Math.Log(r.Effect)))) sb.AppendLine(line);
        sb.AppendLine();
        sb.AppendLine("by fight:");
        sb.Append(fightLines);

        string folder = Path.Combine(library.DataDirectory, "research", "tank-healer",
            Environment.GetEnvironmentVariable("DTAURA_FOLDER") is { Length: > 0 } f ? f : "damage-taken-terms");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{hero}-{label}.txt"), sb.ToString());
        var tsv = new StringBuilder("fight\tt\tability\tname\tschool\tflags\tbylogrule\tcrit\tunmitigated\tarmor\tenginearmor\tlog\tengine\tauras\n");
        foreach (var h in hits)
        {
            tsv.Append(CultureInfo.InvariantCulture, $"{h.Fight}\t{h.Time:F3}\t{h.AbilityId}\t{h.AbilityName}\t{h.School}\t{h.Flags}\t{(h.ByLogRule ? 1 : 0)}\t{(h.Crit ? 1 : 0)}\t{h.Unmitigated:F0}\t{h.Armor:F0}\t{h.EngineArmor:F1}\t{h.Log:F1}\t{h.Engine:F1}\t{string.Join(';', h.Auras.Order())}\n");
        }
        File.WriteAllText(Path.Combine(folder, $"{hero}-{label}.tsv"), tsv.ToString());
        output.WriteLine(sb.ToString());
    }

    private static List<(double From, double To)> Interval(Dictionary<int, List<(double From, double To)>> intervals, int id)
    {
        if (!intervals.TryGetValue(id, out var list)) intervals[id] = list = new();
        return list;
    }

    private static double Ratio(double a, double b) => b == 0 ? 0 : a / b;

    /// <summary>A source with the player's name left out: "hero", "player (Hero)", "enemy Name" or "environment".</summary>
    private static string GenericSource(string source) => source.StartsWith("hero ", StringComparison.Ordinal) ? "hero"
        : source.StartsWith("player ", StringComparison.Ordinal) ? "player " + source[source.LastIndexOf('(')..]
        : source;
}
