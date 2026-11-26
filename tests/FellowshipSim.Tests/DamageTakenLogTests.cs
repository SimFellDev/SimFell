using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// <see cref="SimulationContext.DealDamageTo"/> against the combat logs. For one DPS hero in each of two whole-fight files
/// of data/fights: each enemy hit of the auto attack preset (an ability with a miss, a dodge or a parry in the file) on
/// the player, landed and neither blocked nor absorbed, with no aura on the player of an effect with a modifier of a
/// formula attribute (the effects of codex-export/entities.jsonl). The logged <c>unmitigatedAmount</c> goes through
/// <see cref="SimulationContext.DealDamageTo"/> with the player's Armor of <c>combatantinfo</c>, and the result's
/// <see cref="DamageTaken.Mitigated"/> is against the log's <c>mitigated</c>. Without the files or the export it does nothing.
/// </summary>
public class DamageTakenLogTests(ITestOutputHelper output)
{
    private static readonly string[] FormulaAttributes =
    [
        nameof(StatType.Armor), nameof(StatType.Avoidance), nameof(StatType.IncomingDamageMultiplier), nameof(StatType.PhysicalDamageReduction),
        nameof(StatType.MagicDamageReduction), nameof(StatType.PhysicalIncomingDamageMultiplier), nameof(StatType.MagicalIncomingDamageMultiplier),
        nameof(StatType.AoeIncomingDamageMultiplier), nameof(StatType.DamageMitigationScale), nameof(StatType.BlockDamageReductionMultiplier),
    ];

    [Theory]
    [InlineData("kYCNMwGW6cRKngr2_fight2.raw.json", 1)]
    [InlineData("1p7AXmHfwV9CYMxR_fight30.raw.json", 2)]
    public void Mitigated_Of_A_Physical_Hit_Is_The_Logs(string file, int player)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        string export = Path.Combine(TestPaths.RepositoryRoot, "codex-export", "entities.jsonl");
        if (!File.Exists(path) || !File.Exists(export))
        {
            output.WriteLine($"No {file} in data/fights or no codex-export/entities.jsonl.");
            return;
        }
        var formulaEffects = FormulaEffectLogIds(export);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var players = root.GetProperty("fight").GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        string hero = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .First(a => a.GetProperty("id").GetInt32() == player).GetProperty("subType").GetString()!;
        var events = root.GetProperty("events").EnumerateArray().ToList();

        // The auto attack preset's abilities: those with a miss, a dodge or a parry in the file.
        var autoAttacks = events.Where(e => Str(e, "type") == "damage" && Int(e, "hitType") is 0 or 7 or 8 && !players.Contains(Int(e, "sourceID") ?? 0))
            .Select(e => Int(e, "abilityGameID")).ToHashSet();
        double armor = events.Where(e => Str(e, "type") == "combatantinfo" && Int(e, "sourceID") == player).Select(e => Num(e, "armor")).First();

        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = hero, Armor = armor, Stamina = 500 })) { Deaths = false };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        var onPlayer = new HashSet<int>();
        int compared = 0, within = 0;
        var shares = new Dictionary<double, int>();
        foreach (var e in events)
        {
            string type = Str(e, "type");
            int ability = Int(e, "abilityGameID") ?? 0;
            if (Int(e, "targetID") != player) continue;
            if (type is "applybuff" or "applydebuff" && formulaEffects.Contains(ability)) onPlayer.Add(ability);
            else if (type is "removebuff" or "removedebuff") onPlayer.Remove(ability);
            else if (type == "damage" && !players.Contains(Int(e, "sourceID") ?? 0) && autoAttacks.Contains(ability)
                     && Int(e, "hitType") is 1 or 2 && Num(e, "absorbed") == 0 && Num(e, "blocked") == 0 && Num(e, "unmitigatedAmount") > 0
                     && onPlayer.Count == 0)
            {
                double unmitigated = Num(e, "unmitigatedAmount"), mitigated = Num(e, "mitigated");
                // The logged unmitigated amount has the crit in it: the hit goes through as a hit.
                var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, ability, "Attack", unmitigated, DamageSchool.Physical,
                    EffectCalculationPresets.EnemyPhysicalAutoAttack & ~EffectCalculationFlags.Crit));
                compared++;
                if (Math.Abs(taken.Mitigated - mitigated) <= 0.01 * Math.Max(mitigated, 1)) within++;
                double share = Math.Round(mitigated / unmitigated, 2);
                shares[share] = shares.GetValueOrDefault(share) + 1;
            }
        }

        double armorShare = 1 - DamageTakenFormula.ArmorMultiplier(armor);
        output.WriteLine($"{file} player {player} {hero}, Armor {armor} (mitigated share {armorShare:F4}): {within} of {compared} hits within 1% of the log's mitigated.");
        output.WriteLine("Logged mitigated shares: " + string.Join(", ", shares.OrderByDescending(s => s.Value).Select(s => $"{s.Key:F2} x{s.Value}")));
        Assert.True(compared > 0, $"{file} has no hit to compare.");
        // The armor term is the mitigated share of the hits with no other term: the most common share.
        Assert.True(within >= shares.Values.Max(), $"{within} hits within 1%, {shares.Values.Max()} at the most common logged share.");
    }

    /// <summary>The log IDs (effect ID + 1,000,000) of the export's effects with a modifier of a formula attribute.</summary>
    private static HashSet<int> FormulaEffectLogIds(string export)
    {
        var ids = new HashSet<int>();
        foreach (string line in File.ReadLines(export))
        {
            if (!line.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)) continue;
            using var d = JsonDocument.Parse(line);
            if (!d.RootElement.TryGetProperty("modifiers", out var mods)) continue;
            if (mods.EnumerateArray().Any(m => m.TryGetProperty("attribute", out var a) && FormulaAttributes.Contains(a.GetString())))
                ids.Add(LogIds.Effect(d.RootElement.GetProperty("id").GetInt32()));
        }
        return ids;
    }

    private static string Str(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static double Num(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    private static int? Int(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : null;
}
