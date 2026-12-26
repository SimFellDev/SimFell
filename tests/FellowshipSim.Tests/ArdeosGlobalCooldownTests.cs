using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class ArdeosGlobalCooldownTests
{
    [Fact]
    public void A_Sim_Casts_Incinerate_With_Use_Off_Gcd_Without_Waiting_For_The_Global_Cooldown()
    {
        var casts = FirstCasts("actions+=/fire_ball\nactions+=/incinerate,use_off_gcd=1");

        Assert.Equal([new CastAt(FireBall.AbilityName, 0.0), new CastAt(Incinerate.AbilityName, 0.0)], casts);
    }

    [Fact]
    public void A_Sim_Casts_Incinerate_Without_Use_Off_Gcd_Once_The_Global_Cooldown_Ends()
    {
        var casts = FirstCasts("actions+=/fire_ball,if=!prev.fire_ball\nactions+=/incinerate");

        Assert.Equal(FireBall.AbilityName, casts[0].Name);
        Assert.Equal(Incinerate.AbilityName, casts[1].Name);
        Assert.True(casts[1].Time > 0.0);
    }

    private static List<CastAt> FirstCasts(string apl)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ardeos_character.json")))!;
        var result = new MonteCarloSimulator(build, AplParser.ParseScript(apl))
            .Run(SimTime.FromSeconds(10), iterations: 1, fight: new FightOptions(StartingSpirit: 100), seeds: FightSeeds.Of(1));
        return result.Casts.Take(2).Select(c => new CastAt(c.Name, c.Time)).ToList();
    }
}
