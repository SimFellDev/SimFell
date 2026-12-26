using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class GundeTalentSmokeTests
{
    private const string Apl = """
        actions+=/attack
        actions+=/bloodbound_spirit
        actions+=/fated_strike
        actions+=/reign_in_blood
        actions+=/rupture
        actions+=/slaughter
        actions+=/owed_in_blood
        actions+=/grim_carve
        actions+=/heart_splitter
        actions+=/blood_arc
        actions+=/reavers_edge
        actions+=/double_strike
        """;

    [Fact]
    public void Every_Talent_In_Gundes_Tree_Is_Modeled()
    {
        Assert.Equal(18, Gunde.TalentTree.Length);
        foreach (var slot in Gunde.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Gunde.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    private static Hero Import(IEnumerable<int> talentIds, int[]? legendaryItemIds = null)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "gunde_character.json")))!;
        build.Talents = talentIds.ToList();
        if (legendaryItemIds != null) build.LegendaryItemIds = [.. legendaryItemIds];
        return HeroImporter.Import(build);
    }

    private static TalentSmokeRun Run(IEnumerable<int> talentIds, int targets, int iterations = 10,
        int[]? legendaryItemIds = null)
    {
        var hero = Import(talentIds, legendaryItemIds);
        var gained = new Dictionary<string, int>();
        hero.Auras.OnGained += (aura, _, _) => gained[aura.Def.Name] = gained.GetValueOrDefault(aura.Def.Name) + 1;
        var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(Apl))
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        return new TalentSmokeRun(result, hero, gained);
    }
}
