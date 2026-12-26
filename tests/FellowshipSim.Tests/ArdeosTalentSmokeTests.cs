using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class ArdeosTalentSmokeTests
{
    private const string Apl = """
        actions+=/incinerate
        actions+=/wildfire
        actions+=/pyromania
        actions+=/apocalypse
        actions+=/fire_frogs
        actions+=/fire_ball
        actions+=/searing_blaze,if=!debuff.searing_blaze.up
        actions+=/engulfing_flames
        actions+=/detonate
        actions+=/infernal_wave
        """;

    [Fact]
    public void Every_Talent_In_Ardeos_Tree_Is_Modeled()
    {
        Assert.Equal(18, Ardeos.TalentTree.Length);
        foreach (var slot in Ardeos.TalentTree) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, hero, _) = Run(Ardeos.TalentTree.Select(s => s.TalentId), 1, iterations: 1);
        Assert.DoesNotContain(hero.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    private static TalentSmokeRun Run(IEnumerable<int> talentIds, int targets, int iterations = 10)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ardeos_character.json")))!;
        build.Talents = talentIds.ToList();
        var hero = HeroImporter.Import(build);
        var gained = new Dictionary<string, int>();
        hero.Auras.OnGained += (aura, _, _) => gained[aura.Def.Name] = gained.GetValueOrDefault(aura.Def.Name) + 1;
        var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(Apl))
            .Run(SimTime.FromSeconds(300), iterations, targets, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        return new TalentSmokeRun(result, hero, gained);
    }
}
