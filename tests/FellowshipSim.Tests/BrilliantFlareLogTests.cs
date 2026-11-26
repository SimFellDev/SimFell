using System.Text.Json;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Xavian's heal and absorb against the combat logs, for each Xavian of a whole-fight file of data/fights. The Strength is
/// the player's <c>combatantinfo</c> <c>strength</c>, and the Expertise is its <c>expertise</c> rating's
/// (<see cref="StatDiminishingReturns.FromRating"/>) and the Emerald node Tactician's Accumen of its <c>emerald</c> power
/// (<see cref="Emerald.AllNodes"/>; the rating leaves it out). An event is compared when no aura on Xavian is of an effect
/// with a modifier of a source attribute of the heal or absorb (Strength, PrimaryAttribute, PrimaryAttributeMultiplier,
/// PrimaryAttributeFlatBonus, Expertise, ExpertiseRating, HealScale, OutgoingAbsorptionMultiplier; by the aura's log ID,
/// the effects of codex-export/entities.jsonl; Solar Shield's own effect 2551 aside) and no aura on the target is of an
/// effect with a modifier of IncomingHealMultiplier, IncomingHealSign or IncomingAbsorptionMultiplier.
/// <list type="bullet">
/// <item>Brilliant Flare (ability 1860): each non-crit heal's <c>amount</c> + <c>overheal</c> is within the spread, ±10%, of
/// 7.52 × Strength × (1 + Expertise).</item>
/// <item>Solar Shield (effect 2551, log ID 1002551): each <c>applybuff</c>'s <c>absorb</c> is within 1% of 22.998 ×
/// Strength × (1 + Expertise).</item>
/// </list>
/// Each file's counts are the test's: the 20 files with a Xavian. Two Solar Shields are out of 1% and not yet explained:
/// 1.045 of the expected absorb in b649dhNptyW132Tm fight 5 (the build of qrdKLXWa4yR81gHk fight 2, whose 3 are within) and
/// 1.023 in Fc8v6yWxD14GQMnV fight 19. Without the files or the export it does nothing.
/// </summary>
public class BrilliantFlareLogTests(ITestOutputHelper output)
{
    private static readonly string[] SourceAttributes =
    [
        "Strength", "PrimaryAttribute", "PrimaryAttributeMultiplier", "PrimaryAttributeFlatBonus", "Expertise", "ExpertiseRating",
        nameof(StatType.HealScale), "OutgoingAbsorptionMultiplier",
    ];

    private static readonly string[] TargetAttributes =
        [nameof(StatType.IncomingHealMultiplier), "IncomingHealSign", nameof(StatType.IncomingAbsorptionMultiplier)];

    /// <summary>Game data: <c>Sune.CastedSingleTargetHeal.HealStrengthCoefficient</c> of effect 2573.</summary>
    private const double FlareCoefficient = 7.52;

    /// <summary>Game data: <c>Sune.SingleTargetAbsorb.AbsorbStrengthCoefficient</c> of <c>GE_Sune_SingleTargetAbsorb_Absorb</c>.</summary>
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
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", file);
        string export = Path.Combine(TestPaths.RepositoryRoot, "codex-export", "entities.jsonl");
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

        var stats = new Dictionary<int, (double Strength, double Expertise)>();
        var auras = new Dictionary<int, HashSet<int>>();
        HashSet<int> On(int unit) => auras.TryGetValue(unit, out var set) ? set : auras[unit] = [];
        int flareCount = 0, flareWithin = 0, shieldCount = 0, shieldWithin = 0;
        foreach (var e in root.GetProperty("events").EnumerateArray())
        {
            string type = Str(e, "type");
            int source = Int(e, "sourceID"), target = Int(e, "targetID"), ability = Int(e, "abilityGameID");
            switch (type)
            {
                case "combatantinfo":
                    if (e.TryGetProperty("auras", out var listed)) foreach (var a in listed.EnumerateArray()) On(source).Add(Int(a, "ability"));
                    if (xavians.Contains(source) && !stats.ContainsKey(source)) stats[source] = (Num(e, "strength"), Expertise(e));
                    break;
                case "applybuff" or "applydebuff": On(target).Add(ability); break;
                case "removebuff" or "removedebuff": On(target).Remove(ability); break;
            }
            if (!stats.TryGetValue(source, out var s)) continue;
            bool flare = type == "heal" && ability == FlareId && Int(e, "hitType") == 1;
            bool shield = type == "applybuff" && ability == ShieldLogId;
            if (!flare && !shield) continue;
            if (On(source).Any(a => a != ShieldLogId && sourceEffects.Contains(a)) || On(target).Any(targetEffects.Contains)) continue;
            double expected = (flare ? FlareCoefficient : ShieldCoefficient) * s.Strength * (1 + s.Expertise);
            double logged = flare ? Num(e, "amount") + Num(e, "overheal") : Num(e, "absorb");
            double ratio = logged / expected;
            bool within = Math.Abs(ratio - 1) <= (flare ? Ability.HealSpread / 2 : 0.01);
            output.WriteLine($"  {(flare ? "Brilliant Flare" : "Solar Shield")} {Num(e, "timestamp")}: {logged} of {expected:F1} ({ratio:F4}){(within ? "" : " OUT")}");
            if (flare) { flareCount++; if (within) flareWithin++; }
            else { shieldCount++; if (within) shieldWithin++; }
        }

        output.WriteLine($"{file}: Brilliant Flare {flareWithin} of {flareCount} non-crit heals within the spread, Solar Shield {shieldWithin} of {shieldCount} within 1%.");
        Assert.Equal((flares, flaresWithin, shields, shieldsWithin), (flareCount, flareWithin, shieldCount, shieldWithin));
    }

    /// <summary>
    /// The player's Expertise: its <c>combatantinfo</c> rating's, and the Tactician's Accumen node of the highest rank its
    /// <c>emerald</c> power reaches.
    /// </summary>
    private static double Expertise(JsonElement combatantInfo)
    {
        double emerald = Num(combatantInfo, "emerald");
        var node = Emerald.AllNodes.Where(n => n.Slot == 4 && n.RequiredPower <= emerald).MaxBy(n => n.RequiredPower);
        return StatDiminishingReturns.FromRating(Num(combatantInfo, "expertise")) + (node?.Value("ExpertiseBonus") ?? 0);
    }

    /// <summary>The log IDs (effect ID + 1,000,000) of the export's effects with a modifier of a source and of a target attribute.</summary>
    private static (HashSet<int> Source, HashSet<int> Target) EffectLogIds(string export)
    {
        var source = new HashSet<int>();
        var target = new HashSet<int>();
        foreach (string line in File.ReadLines(export))
        {
            if (!line.StartsWith("{\"$type\":\"effect\"", StringComparison.Ordinal)) continue;
            using var d = JsonDocument.Parse(line);
            if (!d.RootElement.TryGetProperty("modifiers", out var mods) || mods.ValueKind != JsonValueKind.Array) continue;
            int id = LogIds.Effect(d.RootElement.GetProperty("id").GetInt32());
            foreach (var m in mods.EnumerateArray())
            {
                string attribute = Str(m, "attribute");
                if (SourceAttributes.Contains(attribute)) source.Add(id);
                if (TargetAttributes.Contains(attribute)) target.Add(id);
            }
        }
        return (source, target);
    }

    private static string Str(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";
    private static double Num(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
    private static int Int(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? (int)v.GetDouble() : 0;
}
