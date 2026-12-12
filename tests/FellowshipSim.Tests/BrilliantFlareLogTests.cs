using System.Text.Json;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class BrilliantFlareLogTests(ITestOutputHelper output)
{
    private static readonly string[] SourceAttributes =
    [
        "Strength", "PrimaryAttribute", "PrimaryAttributeMultiplier", "PrimaryAttributeFlatBonus", "Expertise", "ExpertiseRating",
        nameof(StatType.HealScale), "OutgoingAbsorptionMultiplier",
    ];

    private static readonly string[] TargetAttributes =
        [nameof(StatType.IncomingHealMultiplier), "IncomingHealSign", nameof(StatType.IncomingAbsorptionMultiplier)];

    private const double FlareCoefficient = 7.52;

    private const double ShieldCoefficient = 22.998;

    private const int FlareId = 1860, ShieldLogId = 1_002_551;

    [Theory]
    [InlineData("b649dhNptyW132Tm_fight5.raw.json", 1, 1, 1, 0)]
    [InlineData("qrdKLXWa4yR81gHk_fight2.raw.json", 1, 1, 3, 3)]
    [InlineData("MaFcV76YpJfBK4DW_fight7.raw.json", 0, 0, 3, 3)]
    [InlineData("p8VJDcBdxa7ghqG3_fight124.raw.json", 0, 0, 2, 2)]
    [InlineData("YC861NTRgLbmw4Qa_fight31.raw.json", 0, 0, 2, 2)]
    [InlineData("1cAfr4DvZKzMqV76_fight10.raw.json", 0, 0, 2, 2)]
    [InlineData("XyGpcHjNaAzgk7mW_fight20.raw.json", 0, 0, 2, 2)]
    [InlineData("XyGpcHjNaAzgk7mW_fight22.raw.json", 0, 0, 1, 1)]
    [InlineData("g6zBdpvJCmh2HfrD_fight31.raw.json", 0, 0, 4, 4)]
    [InlineData("n7zxK8harZT2wjDB_fight9.raw.json", 0, 0, 3, 3)]
    [InlineData("Y4wpb2f3gc8LqJDX_fight25.raw.json", 0, 0, 2, 2)]
    [InlineData("Fc8v6yWxD14GQMnV_fight19.raw.json", 0, 0, 1, 0)]
    [InlineData("3ZFzwxmn4JaYqR12_fight1.raw.json", 0, 0, 0, 0)]
    [InlineData("3ZFzwxmn4JaYqR12_fight3.raw.json", 0, 0, 0, 0)]
    [InlineData("CwmX2Tb8GA6hyc1v_fight8.raw.json", 0, 0, 0, 0)]
    [InlineData("d1LvbCpBWXRM8Hcm_fight14.raw.json", 0, 0, 0, 0)]
    [InlineData("gd6ByNrf81jc9aWw_fight3.raw.json", 0, 0, 0, 0)]
    [InlineData("Y4wpb2f3gc8LqJDX_fight14.raw.json", 0, 0, 0, 0)]
    [InlineData("zgxBpVKw2m71cDdk_fight5.raw.json", 0, 0, 0, 0)]
    [InlineData("zVQhq7LYC69mxATr_fight2.raw.json", 0, 0, 0, 0)]
    public void Brilliant_Flare_And_Solar_Shield_Are_Their_Coefficients_Of_Strength_And_Expertise(string file, int flares, int flaresWithin,
        int shields, int shieldsWithin)
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        var export = Path.Combine(TestPaths.RepositoryRoot, "codex-export", "entities.jsonl");
        if (!File.Exists(path) || !File.Exists(export))
        {
            output.WriteLine($"No {file} in data/fights or no codex-export/entities.jsonl.");
            return;
        }
        var (sourceEffects, targetEffects) = EffectLogIds(export);
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        var xavians = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .Where(a => Str(a, "type") == "Player" && Str(a, "subType") == "Xavian").Select(a => a.GetProperty("id").GetInt32()).ToHashSet();

        var stats = new Dictionary<int, CombatantStats>();
        var auras = new Dictionary<int, HashSet<int>>();
        HashSet<int> On(int unit) => auras.TryGetValue(unit, out var set) ? set : auras[unit] = [];
        var flareCount = 0;
        var flareWithin = 0;
        var shieldCount = 0;
        var shieldWithin = 0;
        foreach (var logEvent in root.GetProperty("events").EnumerateArray())
        {
            var type = Str(logEvent, "type");
            var source = Int(logEvent, "sourceID");
            var target = Int(logEvent, "targetID");
            var ability = Int(logEvent, "abilityGameID");
            switch (type)
            {
                case "combatantinfo":
                    if (logEvent.TryGetProperty("auras", out var listed)) foreach (var aura in listed.EnumerateArray()) On(source).Add(Int(aura, "ability"));
                    if (xavians.Contains(source) && !stats.ContainsKey(source)) stats[source] = new CombatantStats(Num(logEvent, "strength"), Expertise(logEvent));
                    break;
                case "applybuff" or "applydebuff": On(target).Add(ability); break;
                case "removebuff" or "removedebuff": On(target).Remove(ability); break;
            }
            if (!stats.TryGetValue(source, out var combatant)) continue;
            var flare = type == "heal" && ability == FlareId && Int(logEvent, "hitType") == 1;
            var shield = type == "applybuff" && ability == ShieldLogId;
            if (!flare && !shield) continue;
            if (On(source).Any(a => a != ShieldLogId && sourceEffects.Contains(a)) || On(target).Any(targetEffects.Contains)) continue;
            var expected = (flare ? FlareCoefficient : ShieldCoefficient) * combatant.Strength * (1 + combatant.Expertise);
            var logged = flare ? Num(logEvent, "amount") + Num(logEvent, "overheal") : Num(logEvent, "absorb");
            var ratio = logged / expected;
            var within = Math.Abs(ratio - 1) <= (flare ? Ability.HealSpread / 2 : 0.01);
            output.WriteLine($"  {(flare ? "Brilliant Flare" : "Solar Shield")} {Num(logEvent, "timestamp")}: {logged} of {expected:F1} ({ratio:F4}){(within ? "" : " OUT")}");
            if (flare) { flareCount++; if (within) flareWithin++; }
            else { shieldCount++; if (within) shieldWithin++; }
        }

        output.WriteLine($"{file}: Brilliant Flare {flareWithin} of {flareCount} non-crit heals within the spread, Solar Shield {shieldWithin} of {shieldCount} within 1%.");
        Assert.Equal(flares, flareCount);
        Assert.Equal(flaresWithin, flareWithin);
        Assert.Equal(shields, shieldCount);
        Assert.Equal(shieldsWithin, shieldWithin);
    }

    private static double Expertise(JsonElement combatantInfo)
    {
        var emerald = Num(combatantInfo, "emerald");
        var node = Emerald.AllNodes.Where(n => n.Slot == 4 && n.RequiredPower <= emerald).MaxBy(n => n.RequiredPower);
        return StatDiminishingReturns.FromRating(Num(combatantInfo, "expertise")) + (node?.Value(GemValue.ExpertiseBonus) ?? 0);
    }

    private readonly record struct CombatantStats(double Strength, double Expertise);

    private readonly record struct EffectLogIdSets(HashSet<int> Source, HashSet<int> Target);

    private static EffectLogIdSets EffectLogIds(string export)
    {
        var source = new HashSet<int>();
        var target = new HashSet<int>();
        foreach (var line in File.ReadLines(export))
        {
            if (!line.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)) continue;
            using var document = JsonDocument.Parse(line);
            if (!document.RootElement.TryGetProperty("modifiers", out var mods) || mods.ValueKind != JsonValueKind.Array) continue;
            var id = LogIds.Effect(document.RootElement.GetProperty("id").GetInt32());
            foreach (var modifier in mods.EnumerateArray())
            {
                var attribute = Str(modifier, "attribute");
                if (SourceAttributes.Contains(attribute)) source.Add(id);
                if (TargetAttributes.Contains(attribute)) target.Add(id);
            }
        }
        return new EffectLogIdSets(source, target);
    }

    private static string Str(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
    private static double Num(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;
    private static int Int(JsonElement element, string key) => element.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.Number ? (int)value.GetDouble() : 0;
}
