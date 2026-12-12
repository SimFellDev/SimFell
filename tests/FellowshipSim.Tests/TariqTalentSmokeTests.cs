using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Talents;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class TariqTalentSmokeTests(ITestOutputHelper output)
{
    private const string Apl = """
        actions+=/thunder_call
        actions+=/raging_tempest
        actions+=/focused_wrath
        actions+=/leap_smash
        actions+=/culling_strike
        actions+=/chain_lightning
        actions+=/hammer_storm,if=active_enemies>=3
        actions+=/skull_crusher
        actions+=/heavy_strike
        actions+=/face_breaker
        actions+=/wild_swing
        """;

    private static readonly int[] BaseTalents =
    [
        HighRoad.TalentId, SquareHammer.TalentId, Sledgehammer.TalentId, MouthForWar.TalentId, Bloodline.TalentId,
        RideTheLightning.TalentId, FarBeyondDriven.TalentId,
    ];

    [Theory]
    [InlineData(LeftHandPath.TalentId, "damage:Face Breaker")]
    [InlineData(RideTheLightning.TalentId, "aura:Ride the Lightning")]
    [InlineData(SquareHammer.TalentId, "aura:Square Hammer: Active")]
    [InlineData(BloodAndThunder.TalentId, "damage:Chain Lightning")]
    [InlineData(TheMotherload.TalentId, "damage:Chain Lightning")]
    [InlineData(MouthForWar.TalentId, "more:aura:Focused Wrath")]
    [InlineData(Thunderstruck.TalentId, "damage:Chain Lightning")]
    [InlineData(Pneuma.TalentId, "damage:Culling Strike")]
    [InlineData(Sledgehammer.TalentId, "damage:Sledgehammer", 2)]
    [InlineData(FarBeyondDriven.TalentId, "aura:Far Beyond Driven")]
    [InlineData(KillEmAll.TalentId, "aura:Kill Em All")]
    [InlineData(AceOfSpades.TalentId, "damage:Chain Lightning")]
    [InlineData(Schism.TalentId, "aura:Schism - Hammer Storm")]
    [InlineData(ThemBones.TalentId, "damage:Skull Crusher")]
    [InlineData(CrackTheSky.TalentId, "damage:Thunder Call: Skull Crusher")]
    [InlineData(KillingInTheName.TalentId, "damage:Culling Strike")]
    public void Talent_Is_Modeled_And_Takes_Effect(int talentId, string evidence, int minTargets = 1)
    {
        foreach (var targets in new[] { 1, 8 }.Where(t => t >= minTargets))
        {
            var without = BaseTalents.Where(t => t != talentId).ToArray();
            var (result, hero, gained) = Run([.. without, talentId], targets, legendaryItemId: ExecutionersGrin.LegsItemId);
            Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
            Assert.Contains(hero.Talents, t => t.Id == talentId);
            Assert.True(result.MeanDps > 0);
            var more = evidence.StartsWith("more:");
            var shown = more ? evidence["more:".Length..] : evidence;
            var amount = Amount(result, gained, shown);
            var baseline = 0.0;
            if (more)
            {
                var (baseResult, _, baseGained) = Run(without, targets, legendaryItemId: ExecutionersGrin.LegsItemId);
                baseline = Amount(baseResult, baseGained, shown);
            }
            output.WriteLine($"Talent {talentId} on {targets} target(s): {result.MeanDps:N0} DPS, {shown} -> {amount:N0} (without: {baseline:N0})");
            Assert.True(amount > baseline, $"Talent {talentId}: no {evidence} on {targets} target(s)");
        }
    }

    [Theory]
    [InlineData(SlayersMosh.HeadItemId, "debuff:Slayer's Mosh")]
    [InlineData(ExecutionersGrin.LegsItemId, "aura:Executioner's Grin")]
    [InlineData(ThunderingVortex.ChestItemId, "aura:Thundering Vortex")]
    public void Legendary_Is_Modeled_And_Takes_Effect(int itemId, string evidence)
    {
        var (result, hero, gained) = Run(BaseTalents, 3, legendaryItemId: itemId);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Legendary"));
        Assert.Single(hero.Legendaries);
        var amount = Amount(result, gained, evidence);
        output.WriteLine($"Legendary item {itemId}: {result.MeanDps:N0} DPS, {evidence} -> {amount:N0}");
        Assert.True(amount > 0, $"Legendary item {itemId}: no {evidence}");
    }

    [Fact]
    public void Every_Talent_In_Tariqs_Tree_Is_Modeled()
    {
        Assert.Equal(18, Tariq.TalentTree.Length);
        foreach (var slot in Tariq.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Tariq.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    private static double Amount(MonteCarloResult result, Dictionary<string, int> gained, string evidence)
    {
        var parts = evidence.Split(':', 2);
        return parts[0] switch
        {
            "aura" => gained.GetValueOrDefault(parts[1]),
            "debuff" => gained.GetValueOrDefault(evidence),
            _ => result.AbilityDpsBreakdown.GetValueOrDefault(parts[1]),
        };
    }

    private readonly record struct SmokeRun(MonteCarloResult Result, Hero Hero, Dictionary<string, int> Gained);

    private static SmokeRun Run(IEnumerable<int> talentIds, int targets,
        int iterations = 10, int? legendaryItemId = null)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "tariq_character.json")))!;
        build.Talents = talentIds.ToList();
        build.LegendaryItemIds = legendaryItemId is { } id ? [id] : [];
        var hero = HeroImporter.Import(build);
        var gained = new Dictionary<string, int>();
        hero.Auras.OnGained += (aura, _, _) => gained[aura.Def.Name] = gained.GetValueOrDefault(aura.Def.Name) + 1;
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.Target == null) return;
            foreach (var aura in hit.Target.Auras.Active(hit.Timestamp)) gained[$"debuff:{aura.Def.Name}"] = gained.GetValueOrDefault($"debuff:{aura.Def.Name}") + 1;
        };
        var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(Apl))
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1);
        return new SmokeRun(result, hero, gained);
    }
}
