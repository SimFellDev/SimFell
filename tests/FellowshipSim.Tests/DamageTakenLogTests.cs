using System.Text.Json;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons.Affixes;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class DamageTakenLogTests(ITestOutputHelper output)
{
    private static readonly string[] FormulaAttributes =
    [
        nameof(StatType.Armor), nameof(StatType.Avoidance), nameof(StatType.IncomingDamageMultiplier), nameof(StatType.PhysicalDamageReduction),
        nameof(StatType.MagicDamageReduction), nameof(StatType.PhysicalIncomingDamageMultiplier), nameof(StatType.MagicalIncomingDamageMultiplier),
        nameof(StatType.AoeIncomingDamageMultiplier), nameof(StatType.DamageMitigationScale), nameof(StatType.BlockDamageReductionMultiplier),
    ];

    [Theory]
    [InlineData("kYCNMwGW6cRKngr2_fight2.raw.json", 1, 53)]
    [InlineData("1p7AXmHfwV9CYMxR_fight30.raw.json", 2, 8)]
    public void Mitigated_Of_A_Physical_Hit_Is_The_Logs(string file, int player, int hits)
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        var export = Path.Combine(TestPaths.RepositoryRoot, "codex-export", "entities.jsonl");
        if (!File.Exists(path) || !File.Exists(export))
        {
            output.WriteLine($"No {file} in data/fights or no codex-export/entities.jsonl.");
            return;
        }
        var formulaEffects = FormulaEffectLogIds(export);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var players = root.GetProperty("fight").GetProperty("friendlyPlayers").EnumerateArray().Select(p => p.GetInt32()).ToHashSet();
        var hero = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .First(a => a.GetProperty("id").GetInt32() == player).GetProperty("subType").GetString()!;
        var events = root.GetProperty("events").EnumerateArray().ToList();

        var autoAttacks = events.Where(e => Str(e, "type") == "damage" && Int(e, "hitType") is 0 or 7 or 8 && !players.Contains(Int(e, "sourceID") ?? 0))
            .Select(e => Int(e, "abilityGameID")).ToHashSet();
        var armor = events.Where(e => Str(e, "type") == "combatantinfo" && Int(e, "sourceID") == player).Select(e => Num(e, "armor")).First();

        var ctx = new SimulationContext(HeroImporter.Import(new CharacterBuild { Hero = hero, Armor = armor, Stamina = 500 })) { Deaths = false };
        ctx.Outcomes = new ScriptedIncomingHits(ctx.Outcomes);
        var enemy = ctx.AddEnemy(1, 1, "Enemy");
        var onPlayer = new HashSet<int>();
        var compared = 0;
        var within = 0;
        foreach (var logEvent in events)
        {
            var type = Str(logEvent, "type");
            var ability = Int(logEvent, "abilityGameID") ?? 0;
            if (Int(logEvent, "targetID") != player) continue;
            var defensive = formulaEffects.Contains(ability) || ability == StormShield.Shield.LogId;
            if (type is "applybuff" or "applydebuff" && defensive) onPlayer.Add(ability);
            else if (type is "removebuff" or "removedebuff") onPlayer.Remove(ability);
            else if (type == "damage" && !players.Contains(Int(logEvent, "sourceID") ?? 0) && autoAttacks.Contains(ability)
                     && Int(logEvent, "hitType") is 1 or 2 && Num(logEvent, "absorbed") == 0 && Num(logEvent, "blocked") == 0 && Num(logEvent, "unmitigatedAmount") > 0
                     && onPlayer.Count == 0 && logEvent.TryGetProperty("targetResources", out var resources)
                     && Num(resources, "hitPoints") <= Num(resources, "maxHitPoints"))
            {
                var unmitigated = Num(logEvent, "unmitigatedAmount");
                var mitigated = Num(logEvent, "mitigated");
                var max = Num(resources, "maxHitPoints");
                var before = (Num(resources, "hitPoints") + Num(logEvent, "amount")) / max;
                var resonatingSoul = Sapphire.ResonatingSoulAura(Sapphire.AllNodes[7], before);
                ctx.Player.Auras.Remove(Sapphire.ResonatingSoulAura(Sapphire.AllNodes[7], 0.5)!, SimTime.Zero);
                if (resonatingSoul != null) ctx.Player.Auras.Apply(resonatingSoul, SimTime.Zero);
                var taken = ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(enemy, ability, "Attack", unmitigated, DamageSchool.Physical,
                    EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags));
                compared++;
                if (Math.Abs(taken.Mitigated - mitigated) <= 0.01 * Math.Max(mitigated, 1)) within++;
                else output.WriteLine($"  {Num(logEvent, "timestamp")}: mitigated {taken.Mitigated:F0}, log {mitigated}, health before {before:F3}");
            }
        }

        output.WriteLine($"{file} player {player} {hero}, Armor {armor}: {within} of {compared} hits within 1% of the log's mitigated.");
        Assert.Equal(hits, compared);
        Assert.Equal(compared, within);
    }

    private static HashSet<int> FormulaEffectLogIds(string export)
    {
        var ids = new HashSet<int>();
        foreach (var line in File.ReadLines(export))
        {
            if (!line.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)) continue;
            using var document = JsonDocument.Parse(line);
            if (!document.RootElement.TryGetProperty("modifiers", out var mods)) continue;
            if (mods.EnumerateArray().Any(m => m.TryGetProperty("attribute", out var attribute) && FormulaAttributes.Contains(attribute.GetString())))
                ids.Add(LogIds.Effect(document.RootElement.GetProperty("id").GetInt32()));
        }
        return ids;
    }

    private static string Str(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    private static double Num(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
    private static int? Int(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? (int)value.GetDouble() : null;
}
