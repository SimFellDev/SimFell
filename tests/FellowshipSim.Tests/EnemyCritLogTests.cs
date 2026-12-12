using System.Globalization;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class EnemyCritLogTests(ITestOutputHelper output)
{
    private sealed record Hit(string Dungeon, string Creature, int Ability, string AbilityName, bool Crit, double Unmitigated, double? Dot,
        string TargetHero, double[]? Dots = null);

    private readonly record struct AngleConvention(int Quarter, bool Mirror);

    private readonly record struct ActorEntry(string Name, string Type, string SubType);

    private readonly record struct CreatureAbilityKey(string Creature, int Ability, string AbilityName);

    private static readonly AngleConvention[] Conventions = [.. Enumerable.Range(0, 4).SelectMany(k => new[] { new AngleConvention(k, false), new AngleConvention(k, true) })];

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
        var fights = Path.Combine(TestPaths.RepositoryRoot, "data", "fights");
        var hits = new List<Hit>();
        var minFacing = double.MaxValue;
        var maxFacing = double.MinValue;
        foreach (var file in Directory.GetFiles(fights, "*_fight*.raw.json").Where(f => !Path.GetFileName(f).Contains("_p", StringComparison.Ordinal)))
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            var root = doc.RootElement;
            var dungeon = root.GetProperty("fight").GetProperty("name").GetString() ?? "?";
            if (only != null && !only.Contains(dungeon)) continue;
            var actors = new Dictionary<int, ActorEntry>();
            foreach (var actorElement in root.GetProperty("master_data").GetProperty("actors").EnumerateArray())
            {
                actors[actorElement.GetProperty("id").GetInt32()] = new ActorEntry(actorElement.GetProperty("name").GetString() ?? "", actorElement.GetProperty("type").GetString() ?? "",
                    actorElement.GetProperty("subType").GetString() ?? "");
            }
            var abilities = new Dictionary<int, string>();
            foreach (var abilityElement in root.GetProperty("master_data").GetProperty("abilities").EnumerateArray())
            {
                if (abilityElement.TryGetProperty("gameID", out var gameIdElement) && gameIdElement.TryGetInt32(out var id)) abilities[id] = abilityElement.TryGetProperty("name", out var nameElement) ? nameElement.GetString() ?? "" : "";
            }
            foreach (var eventElement in root.GetProperty("events").EnumerateArray())
            {
                if (eventElement.GetProperty("type").GetString() != "damage") continue;
                if (!eventElement.TryGetProperty("sourceID", out var sourceElement) || !eventElement.TryGetProperty("targetID", out var targetElement)) continue;
                var source = sourceElement.GetInt32();
                var target = targetElement.GetInt32();
                if (!actors.TryGetValue(target, out var tgt) || tgt.Type != LogActorTypes.Player) continue;
                if (actors.TryGetValue(source, out var src) && src.Type == LogActorTypes.Player) continue;
                if (!eventElement.TryGetProperty("hitType", out var hitTypeElement)) continue;
                var hitType = hitTypeElement.GetInt32();
                if (hitType is ReplayScriptBuilder.HitTypeMiss or ReplayScriptBuilder.HitTypeDodge or 8 or 10) continue;
                if (eventElement.TryGetProperty("tick", out var tick) && tick.ValueKind == JsonValueKind.True) continue;
                var crit = hitType is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit;
                var unmitigated = eventElement.TryGetProperty("unmitigatedAmount", out var unmitigatedElement) ? unmitigatedElement.GetDouble() : 0;
                if (unmitigated <= 0) continue;
                var ability = eventElement.GetProperty("abilityGameID").GetInt32();
                double? dot = null;
                double[]? dots = null;
                if (eventElement.TryGetProperty("sourceResources", out var sourceResources) && eventElement.TryGetProperty("targetResources", out var targetResources)
                    && sourceResources.TryGetProperty("x", out var sourceX) && targetResources.TryGetProperty("x", out var targetX) && targetResources.TryGetProperty("facing", out var targetFacing))
                {
                    var facing = targetFacing.GetDouble();
                    minFacing = Math.Min(minFacing, facing);
                    maxFacing = Math.Max(maxFacing, facing);
                    var deltaX = sourceX.GetDouble() - targetX.GetDouble();
                    var deltaY = sourceResources.GetProperty("y").GetDouble() - targetResources.GetProperty("y").GetDouble();
                    var length = Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
                    var angle = facing / 100.0;
                    if (length > 0)
                    {
                        dot = (Math.Cos(angle) * deltaX + Math.Sin(angle) * deltaY) / length;
                        dots = Conventions.Select(c =>
                        {
                            var rotation = (c.Mirror ? -angle : angle) + c.Quarter * Math.PI / 2;
                            return (Math.Cos(rotation) * deltaX + Math.Sin(rotation) * deltaY) / length;
                        }).ToArray();
                    }
                }
                hits.Add(new Hit(dungeon, src.Name ?? $"actor {source}", ability, abilities.GetValueOrDefault(ability, ""), crit, unmitigated, dot, tgt.SubType, dots));
            }
        }

        var builder = new StringBuilder();
        builder.AppendLine(CultureInfo.InvariantCulture, $"enemy hits on players (landed, no tick): {hits.Count}, crits {hits.Count(h => h.Crit)}; target facing from {minFacing} to {maxFacing}");
        string[] tanks = ["Helena", "Meiko", "Xavian"];
        var tankAutos = hits.Where(h => tanks.Contains(h.TargetHero) && h.AbilityName == "Attack" && h.Dots != null).ToList();
        builder.AppendLine(CultureInfo.InvariantCulture, $"tanks' auto attacks with positions: {tankAutos.Count}, crits {tankAutos.Count(h => h.Crit)}; by angle convention (quarter turns, mirror):");
        for (var c = 0; c < Conventions.Length; c++)
        {
            var conventionIndex = c;
            Dots(builder, $"  {Conventions[c].Quarter} {(Conventions[c].Mirror ? "mirror" : "plain ")}",
                tankAutos.Select(h => h with { Dot = h.Dots![conventionIndex] }).ToList());
        }
        foreach (var dungeonHits in hits.GroupBy(h => h.Dungeon).OrderBy(g => g.Key))
        {
            builder.AppendLine();
            builder.AppendLine(CultureInfo.InvariantCulture, $"{dungeonHits.Key}: {dungeonHits.Count()} hits, {dungeonHits.Count(h => h.Crit)} crits ({Share(dungeonHits.Count(h => h.Crit), dungeonHits.Count()):P2})");
            foreach (var role in dungeonHits.GroupBy(h => h.TargetHero).OrderBy(g => g.Key))
                builder.AppendLine(CultureInfo.InvariantCulture, $"  on {role.Key}: {role.Count()} hits, {role.Count(h => h.Crit)} crits ({Share(role.Count(h => h.Crit), role.Count()):P2})");
            Dots(builder, "  all", dungeonHits.ToList());
            builder.AppendLine("  creature                        ability                          hits   crits  rate     crit/median normal");
            foreach (var abilityHits in dungeonHits.GroupBy(h => new CreatureAbilityKey(h.Creature, h.Ability, h.AbilityName)).Where(g => g.Count() >= 30 || g.Any(h => h.Crit)).OrderByDescending(g => g.Count()))
            {
                var normal = abilityHits.Where(h => !h.Crit).Select(h => h.Unmitigated).Order().ToList();
                var median = normal.Count > 0 ? normal[normal.Count / 2] : 0;
                var crits = abilityHits.Where(h => h.Crit).Select(h => h.Unmitigated / median).Order().ToList();
                var ratio = crits.Count > 0 && median > 0 ? crits[crits.Count / 2].ToString("F3", CultureInfo.InvariantCulture) : "-";
                builder.AppendLine(CultureInfo.InvariantCulture, $"  {abilityHits.Key.Creature.PadRight(30)[..30]}  {($"{abilityHits.Key.Ability} {abilityHits.Key.AbilityName}").PadRight(32)[..32]} {abilityHits.Count(),5}  {crits.Count,5}  {Share(crits.Count, abilityHits.Count()),6:P2}  {ratio}");
            }
        }
        var folder = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "damage-taken-terms");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "enemy-crits.txt"), builder.ToString());
        output.WriteLine(builder.ToString());
    }

    private static void Dots(StringBuilder builder, string label, List<Hit> hits)
    {
        double[] edges = [-1.01, -0.6428, 0.0, 0.6428, 1.01];
        var withDot = hits.Where(h => h.Dot.HasValue).ToList();
        builder.Append(CultureInfo.InvariantCulture, $"{label} by facing dot (hits / crits / crit rate):");
        for (var i = 0; i < edges.Length - 1; i++)
        {
            var band = withDot.Where(h => h.Dot >= edges[i] && h.Dot < edges[i + 1]).ToList();
            builder.Append(CultureInfo.InvariantCulture, $"  [{edges[i]:F2},{edges[i + 1]:F2}) {band.Count}/{band.Count(h => h.Crit)}/{Share(band.Count(h => h.Crit), band.Count):P2}");
        }
        builder.AppendLine();
    }

    private static double Share(int part, int total) => total == 0 ? 0 : (double)part / total;
}
