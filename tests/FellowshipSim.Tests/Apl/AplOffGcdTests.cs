using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Apl;

public class AplOffGcdTests
{
    [Theory]
    [InlineData("ice_blitz,use_off_gcd=1", true, false)]
    [InlineData("ice_blitz,use_while_casting=1", false, true)]
    [InlineData("ice_blitz,use_off_gcd=0", false, false)]
    public void The_Flags_Are_Read_From_The_Action_Line(string line, bool offGcd, bool whileCasting)
    {
        var action = AplParser.ParseActionLine($"actions={line}")!;

        Assert.Equal(offGcd, action.UseOffGcd);
        Assert.Equal(whileCasting, action.UseWhileCasting);
    }

    [Fact]
    public void An_Action_With_Use_While_Casting_Goes_During_A_Cast()
    {
        var casts = Casts("actions=ice_blitz,use_while_casting=1,if=prev.frost_bolt\nactions+=/frost_bolt");

        Assert.Equal([new CastAt(IceBlitz.AbilityName, 0.0), new CastAt(FrostBolt.AbilityName, 0.0)], casts.Take(2));
    }

    [Fact]
    public void An_Action_Without_Use_While_Casting_Waits_For_The_Cast_To_End()
    {
        var casts = Casts("actions=ice_blitz,if=prev.frost_bolt\nactions+=/frost_bolt");

        Assert.Equal(new CastAt(FrostBolt.AbilityName, 0.0), casts[0]);
        Assert.Equal(IceBlitz.AbilityName, casts[1].Name);
        Assert.True(casts[1].Time > 0.0);
    }

    private static List<CastAt> Casts(string apl)
    {
        var build = System.Text.Json.JsonSerializer.Deserialize<CharacterBuild>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "rime_character.json")))!;
        var fight = new MonteCarloSimulator(build, AplParser.ParseScript(apl)).RollFight(0, SimTime.FromSeconds(5), FightSeeds.Of(1));
        return fight.Casts.Select(c => new CastAt(c.Name, c.Time)).ToList();
    }
}
