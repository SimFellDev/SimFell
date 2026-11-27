using System.Globalization;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The enemies' crits on players in the whole-fight files of data/fights: for each dungeon, creature and ability, the hits
/// and crits, a crit's <c>unmitigatedAmount</c> over the median of the ability's normal hits, and the angle between each
/// target's facing and the way to its attacker. ENEMYCRIT_DUNGEONS names the dungeons (comma-separated; all without it).
/// ENEMYCRIT=1 runs it. The result is data/research/tank-healer/damage-taken-terms/enemy-crits.txt.
/// </summary>
public class EnemyCritLogTests(ITestOutputHelper output)
{
    private sealed record Hit(string Dungeon, string Creature, int Ability, string AbilityName, bool Crit, double Unmitigated, double? Dot,
        string TargetHero, double[]? Dots = null);

    /// <summary>The angle conventions tried for the logged facing (hundredths of a radian): a quarter-turn offset k and a mirror.</summary>
    private static readonly (int Quarter, bool Mirror)[] Conventions = [.. Enumerable.Range(0, 4).SelectMany(k => new[] { (k, false), (k, true) })];

    [Fact]
    public void Enemy_Crits_On_Players()
    {
        if (Environment.GetEnvironmentVariable("ENEMYCRIT") != "1")
        {
            output.WriteLine("ENEMYCRIT is not 1; nothing to measure.");
            return;
        }
        var only = Environment.GetEnvironmentVariable("ENEMYCRIT_DUNGEONS") is { Length: > 0 } list
            ? list.Split(',', StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase) : null;
        string fights = Path.Combine(TestPaths.RepositoryRoot, "data", "fights");
        var hits = new List<Hit>();
        double minFacing = double.MaxValue, maxFacing = double.MinValue;
        foreach (string file in Directory.GetFiles(fights, "*_fight*.raw.json").Where(f => !Path.GetFileName(f).Contains("_p", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            var root = doc.RootElement;
            string dungeon = root.GetProperty("fight").GetProperty("name").GetString() ?? "?";
            if (only != null && !only.Contains(dungeon)) continue;
            var actors = new Dictionary<int, (string Name, string Type, string SubType)>();
            foreach (var a in root.GetProperty("master_data").GetProperty("actors").EnumerateArray())
            {
                actors[a.GetProperty("id").GetInt32()] = (a.GetProperty("name").GetString() ?? "", a.GetProperty("type").GetString() ?? "",
                    a.GetProperty("subType").GetString() ?? "");
            }
            var abilities = new Dictionary<int, string>();
            foreach (var a in root.GetProperty("master_data").GetProperty("abilities").EnumerateArray())
            {
                if (a.TryGetProperty("gameID", out var g) && g.TryGetInt32(out int id)) abilities[id] = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            }
            foreach (var e in root.GetProperty("events").EnumerateArray())
            {
                if (e.GetProperty("type").GetString() != "damage") continue;
                if (!e.TryGetProperty("sourceID", out var s) || !e.TryGetProperty("targetID", out var t)) continue;
                int source = s.GetInt32(), target = t.GetInt32();
                if (!actors.TryGetValue(target, out var tgt) || tgt.Type != "Player") continue;
                if (actors.TryGetValue(source, out var src) && src.Type == "Player") continue;
                if (!e.TryGetProperty("hitType", out var ht)) continue;
                int hitType = ht.GetInt32();
                if (hitType is ReplayScriptBuilder.HitTypeMiss or ReplayScriptBuilder.HitTypeDodge or 8 or 10) continue; // misses, dodges, parries, immune
                if (e.TryGetProperty("tick", out var tick) && tick.ValueKind == JsonValueKind.True) continue;
                bool crit = hitType is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit;
                double unmitigated = e.TryGetProperty("unmitigatedAmount", out var u) ? u.GetDouble() : 0;
                if (unmitigated <= 0) continue;
                int ability = e.GetProperty("abilityGameID").GetInt32();
                double? dot = null;
                double[]? dots = null;
                if (e.TryGetProperty("sourceResources", out var sr) && e.TryGetProperty("targetResources", out var tr)
                    && sr.TryGetProperty("x", out var sx) && tr.TryGetProperty("x", out var tx) && tr.TryGetProperty("facing", out var tf))
                {
                    double facing = tf.GetDouble();
                    minFacing = Math.Min(minFacing, facing);
                    maxFacing = Math.Max(maxFacing, facing);
                    double dx = sx.GetDouble() - tx.GetDouble(), dy = sr.GetProperty("y").GetDouble() - tr.GetProperty("y").GetDouble();
                    double len = Math.Sqrt(dx * dx + dy * dy);
                    // Facing in hundredths of a radian.
                    double angle = facing / 100.0;
                    if (len > 0)
                    {
                        dot = (Math.Cos(angle) * dx + Math.Sin(angle) * dy) / len;
                        dots = Conventions.Select(c =>
                        {
                            double a = (c.Mirror ? -angle : angle) + c.Quarter * Math.PI / 2;
                            return (Math.Cos(a) * dx + Math.Sin(a) * dy) / len;
                        }).ToArray();
                    }
                }
                hits.Add(new Hit(dungeon, src.Name ?? $"actor {source}", ability, abilities.GetValueOrDefault(ability, ""), crit, unmitigated, dot, tgt.SubType, dots));
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"enemy hits on players (landed, no tick): {hits.Count}, crits {hits.Count(h => h.Crit)}; target facing from {minFacing} to {maxFacing}");
        // A tank faces what it tanks: the convention under which the tanks' auto attacks pile up near +1 is the logged one.
        string[] tanks = ["Helena", "Meiko", "Xavian"];
        var tankAutos = hits.Where(h => tanks.Contains(h.TargetHero) && h.AbilityName == "Attack" && h.Dots != null).ToList();
        sb.AppendLine(CultureInfo.InvariantCulture, $"tanks' auto attacks with positions: {tankAutos.Count}, crits {tankAutos.Count(h => h.Crit)}; by angle convention (quarter turns, mirror):");
        for (int c = 0; c < Conventions.Length; c++)
        {
            int i = c;
            Dots(sb, $"  {Conventions[c].Quarter} {(Conventions[c].Mirror ? "mirror" : "plain ")}",
                tankAutos.Select(h => h with { Dot = h.Dots![i] }).ToList());
        }
        foreach (var d in hits.GroupBy(h => h.Dungeon).OrderBy(g => g.Key))
        {
            sb.AppendLine();
            sb.AppendLine(CultureInfo.InvariantCulture, $"{d.Key}: {d.Count()} hits, {d.Count(h => h.Crit)} crits ({Share(d.Count(h => h.Crit), d.Count()):P2})");
            foreach (var role in d.GroupBy(h => h.TargetHero).OrderBy(g => g.Key))
                sb.AppendLine(CultureInfo.InvariantCulture, $"  on {role.Key}: {role.Count()} hits, {role.Count(h => h.Crit)} crits ({Share(role.Count(h => h.Crit), role.Count()):P2})");
            Dots(sb, "  all", d.ToList());
            sb.AppendLine("  creature                        ability                          hits   crits  rate     crit/median normal");
            foreach (var g in d.GroupBy(h => (h.Creature, h.Ability, h.AbilityName)).Where(g => g.Count() >= 30 || g.Any(h => h.Crit)).OrderByDescending(g => g.Count()))
            {
                var normal = g.Where(h => !h.Crit).Select(h => h.Unmitigated).Order().ToList();
                double median = normal.Count > 0 ? normal[normal.Count / 2] : 0;
                var crits = g.Where(h => h.Crit).Select(h => h.Unmitigated / median).Order().ToList();
                string ratio = crits.Count > 0 && median > 0 ? crits[crits.Count / 2].ToString("F3", CultureInfo.InvariantCulture) : "-";
                sb.AppendLine(CultureInfo.InvariantCulture, $"  {g.Key.Creature.PadRight(30)[..30]}  {($"{g.Key.Ability} {g.Key.AbilityName}").PadRight(32)[..32]} {g.Count(),5}  {crits.Count,5}  {Share(crits.Count, g.Count()),6:P2}  {ratio}");
            }
        }
        string folder = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "damage-taken-terms");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "enemy-crits.txt"), sb.ToString());
        output.WriteLine(sb.ToString());
    }

    /// <summary>The share of hits and of crits at each band of the dot of the target's facing with the way to the attacker.</summary>
    private static void Dots(StringBuilder sb, string label, List<Hit> hits)
    {
        double[] edges = [-1.01, -0.6428, 0.0, 0.6428, 1.01];
        var withDot = hits.Where(h => h.Dot.HasValue).ToList();
        sb.Append(CultureInfo.InvariantCulture, $"{label} by facing dot (hits / crits / crit rate):");
        for (int i = 0; i < edges.Length - 1; i++)
        {
            var band = withDot.Where(h => h.Dot >= edges[i] && h.Dot < edges[i + 1]).ToList();
            sb.Append(CultureInfo.InvariantCulture, $"  [{edges[i]:F2},{edges[i + 1]:F2}) {band.Count}/{band.Count(h => h.Crit)}/{Share(band.Count(h => h.Crit), band.Count):P2}");
        }
        sb.AppendLine();
    }

    private static double Share(int a, int b) => b == 0 ? 0 : (double)a / b;
}
