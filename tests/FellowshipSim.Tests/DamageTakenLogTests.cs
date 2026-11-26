using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// <see cref="SimulationContext.DealDamageTo"/> against the combat logs. For one DPS hero in each of two whole-fight files
/// of data/fights: each enemy hit of the auto attack preset (an ability with a miss, a dodge or a parry in the file) on
/// the player, landed and neither blocked nor absorbed, with no aura on the player of an effect with a modifier of a
/// formula attribute (by the aura's log ID: the effects of codex-export/entities.jsonl, and Storm Shield) and with a
/// health reading at or under the player's max. The logged
/// <c>unmitigatedAmount</c> goes through <see cref="SimulationContext.DealDamageTo"/> with the player's Armor of
/// <c>combatantinfo</c> and the player's Resonating Soul - II at the health before the hit, and the result's
/// <see cref="DamageTaken.Mitigated"/> is within 1% of the log's <c>mitigated</c>. Without the files or the export it does
/// nothing.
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
    // Elarion with Sapphire power 1500, Tariq with 1625 (combatantinfo): both have Resonating Soul - II (Sapphire node 8, 1000 power).
    [InlineData("kYCNMwGW6cRKngr2_fight2.raw.json", 1, 53)]
    [InlineData("1p7AXmHfwV9CYMxR_fight30.raw.json", 2, 8)]
    public void Mitigated_Of_A_Physical_Hit_Is_The_Logs(string file, int player, int hits)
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
        foreach (var e in events)
        {
            string type = Str(e, "type");
            int ability = Int(e, "abilityGameID") ?? 0;
            if (Int(e, "targetID") != player) continue;
            // Storm Shield (effect 2700) halves the hits on the player while it holds: the affix's tuning
            // ShieldBuff.IncomingDamageMultiplier 0.5 (ability 1946), which the export has on no effect's modifiers. The affix's
            // package has its modifier.
            bool defensive = formulaEffects.Contains(ability) || ability == StormShield.Shield.LogId;
            if (type is "applybuff" or "applydebuff" && defensive) onPlayer.Add(ability);
            else if (type is "removebuff" or "removedebuff") onPlayer.Remove(ability);
            else if (type == "damage" && !players.Contains(Int(e, "sourceID") ?? 0) && autoAttacks.Contains(ability)
                     && Int(e, "hitType") is 1 or 2 && Num(e, "absorbed") == 0 && Num(e, "blocked") == 0 && Num(e, "unmitigatedAmount") > 0
                     && onPlayer.Count == 0 && e.TryGetProperty("targetResources", out var resources)
                     // A hit with the player's health over its max has no health reading for the gem's term.
                     && Num(resources, "hitPoints") <= Num(resources, "maxHitPoints"))
            {
                double unmitigated = Num(e, "unmitigatedAmount"), mitigated = Num(e, "mitigated");
                // The health before the hit: the log's health after it and the hit's amount.
                double max = Num(resources, "maxHitPoints");
                double before = (Num(resources, "hitPoints") + Num(e, "amount")) / max;
                ctx.Player.Auras.Apply(ResonatingSoul(before), SimTime.Zero);
                // The logged unmitigated amount has the crit in it: the hit goes through as a hit.
                var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, ability, "Attack", unmitigated, DamageSchool.Physical,
                    EffectCalculationPresets.EnemyPhysicalAutoAttack));
                compared++;
                if (Math.Abs(taken.Mitigated - mitigated) <= 0.01 * Math.Max(mitigated, 1)) within++;
                else output.WriteLine($"  {Num(e, "timestamp")}: mitigated {taken.Mitigated:F0}, log {mitigated}, health before {before:F3}");
            }
        }

        output.WriteLine($"{file} player {player} {hero}, Armor {armor}: {within} of {compared} hits within 1% of the log's mitigated.");
        Assert.Equal(hits, compared);
        Assert.Equal(compared, within);
    }

    /// <summary>
    /// Resonating Soul - II at a health share: IncomingDamageMultiplier x (1 − 10 n × 0.003), MultiplyCompound, with
    /// n = floor(round(100 × missing health share) / 10). Game data: Sapphire node 8 (DT_GemDefinitions, 1000 power);
    /// CT_GemConstants <c>GemBonus.IncomingHealMultiplierForMissingHealth.MultiplierPerMissingHealthPercentage.Medium</c> 0.003;
    /// <c>GA_GemBonus_IncomingHealMultiplierForMissingHealth_Base</c> RefreshStacks, ubergraph offsets 1414 to 1933 and 329 to
    /// 1239; effect <c>GE_GemBonus_IncomingHealMultiplierForMissingHealth_IncHealBuff</c>. Its application in a sim is the gem
    /// powers' package.
    /// </summary>
    private static AuraDef ResonatingSoul(double healthShare)
    {
        int steps = (int)Math.Floor(Math.Round(100 * (1 - healthShare), MidpointRounding.AwayFromZero) / 10);
        return AuraDef.Internal("Resonating Soul - II", 0, 1, StatModifier.More(StatType.IncomingDamageMultiplier, 1 - steps * 10 * 0.003));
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
