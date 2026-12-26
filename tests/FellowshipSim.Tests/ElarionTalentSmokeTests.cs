using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Talents;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class ElarionTalentSmokeTests(ITestOutputHelper output)
{
    private const string Apl = """
        actions+=/shoot
        actions+=/event_horizon
        actions+=/skystriders_grace
        actions+=/lunarlight_mark
        actions+=/skystriders_supremacy
        actions+=/starfall_volley
        actions+=/heartseeker_barrage
        actions+=/celestial_shot,if=buff.celestial_impetus.up
        actions+=/highwind_arrow,if=buff.resurgent_winds.up
        actions+=/multishot,if=buff.skystriders_supremacy.up|buff.focused_expanse.up
        actions+=/highwind_arrow
        actions+=/multishot,if=active_enemies>=3
        actions+=/celestial_shot,if=focus>=60
        actions+=/focused_shot
        """;

    private static readonly int[] BaseTalents =
    [
        RepeatingStars.TalentId, LunarlightAffinity.TalentId, FerventSupremacy.TalentId, LastLights.TalentId, LunarFury.TalentId,
        PiercingSeekers.TalentId, SkylitGrace.TalentId, Fusillade.TalentId, RisingMoon.TalentId,
    ];

    [Theory]
    [InlineData(FocusedExpanse.TalentId, "aura:Focused Expanse")]
    [InlineData(ResurgentWinds.TalentId, "aura:Resurgent Winds")]
    [InlineData(RisingMoon.TalentId, "more:aura:Resurgent Winds", 1, ResurgentWinds.TalentId)]
    public void Talent_Is_Modeled_And_Takes_Effect(int talentId, string evidence, int minTargets = 1, int withTalent = 0, int maxTargets = 8)
    {
        foreach (var targets in new[] { 1, 8 }.Where(t => t >= minTargets && t <= maxTargets))
        {
            var without = BaseTalents.Where(t => t != talentId).Concat(withTalent > 0 ? [withTalent] : []).Distinct().ToArray();
            var (result, hero, gained) = Run([.. without, talentId], targets);
            Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
            Assert.Contains(hero.Talents, t => t.Id == talentId);
            Assert.True(result.MeanDps > 0);
            var more = evidence.StartsWith("more:");
            var shown = more ? evidence["more:".Length..] : evidence;
            var amount = Amount(result, gained, shown);
            var baseline = 0.0;
            if (more)
            {
                var (baseResult, _, baseGained) = Run(without, targets);
                baseline = Amount(baseResult, baseGained, shown);
            }
            output.WriteLine($"Talent {talentId} on {targets} target(s): {result.MeanDps:N0} DPS, {shown} -> {amount:N0} (without: {baseline:N0})");
            Assert.True(amount > baseline, $"Talent {talentId}: no {evidence} on {targets} target(s)");
        }
    }

    [Fact]
    public void Every_Talent_In_Elarions_Tree_Is_Modeled()
    {
        Assert.Equal(18, Elarion.TalentTree.Length);
        foreach (var slot in Elarion.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Elarion.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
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

    private static TalentSmokeRun Run(IEnumerable<int> talentIds, int targets,
        int iterations = 10, int? legendaryItemId = null)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "elarion_character.json")))!;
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
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        return new TalentSmokeRun(result, hero, gained);
    }
}
