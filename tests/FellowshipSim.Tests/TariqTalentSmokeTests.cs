using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class TariqTalentSmokeTests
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

    [Fact]
    public void Every_Talent_In_Tariqs_Tree_Is_Modeled()
    {
        Assert.Equal(18, Tariq.TalentTree.Length);
        foreach (var slot in Tariq.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Tariq.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    private static TalentSmokeRun Run(IEnumerable<int> talentIds, int targets,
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
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        return new TalentSmokeRun(result, hero, gained);
    }
}
