using FellowshipSim.Core;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class SimProfileReportRowTests
{
    private const string Lines = "iterations=2\nseed=3\nthreads=1\n";
    private readonly LocalSimEngine _engine = new();

    private readonly record struct SimulatedProfile(string Text, SimProfile Sim, SimResult Result);

    private async Task<SimulatedProfile> SimOf(SimProfileReportRow fixtureRow, string lines = Lines)
    {
        var text = fixtureRow.Profile + "\n" + lines;
        var sim = SimProfile.Parse(text);
        return new SimulatedProfile(text, sim, await _engine.SimulateAsync(sim.Profile, sim.Settings, null));
    }

    [Fact]
    public async Task A_Row_Has_Its_Profiles_Hero_Name_Text_And_Numbers_With_Hps_On_Tanks_And_Healers_And_Dtps_On_Tanks()
    {
        var fixtureRows = SimProfileReportFixture.OneRowOfEachRole;
        Assert.Equal(3, fixtureRows.Count);
        foreach (var expected in fixtureRows)
        {
            var (text, sim, result) = await SimOf(expected);

            var row = SimProfileReportRow.Of(text, sim, result);

            Assert.Equal(expected.Hero, row.Hero);
            Assert.Contains(row.Hero, Catalog.Heroes.Keys);
            Assert.Equal(expected.Role, row.Role);
            Assert.Equal(expected.Color, row.Color);
            Assert.Equal(expected.Portrait, row.Portrait);
            Assert.Equal(sim.Profile.Build.Name, row.ProfileName);
            Assert.Equal(text, row.Profile);
            Assert.Equal(2, row.Iterations);
            Assert.True(row.Dps > 0);
            Assert.Equal(result.MeanDps, row.Dps);
            Assert.Equal(result.Margin, row.DpsMargin);
            Assert.Equal(row.Role is Role.Tank or Role.Healer, row.Hps != null);
            Assert.Equal(row.Role is Role.Dps ? null : result.MeanHps, row.Hps);
            Assert.Equal(row.Role is Role.Tank, row.Dtps != null);
            Assert.Equal(row.Role is Role.Tank ? result.Dtps?.Dtps : null, row.Dtps);
        }
    }

    [Fact]
    public void A_Profile_Of_No_Catalog_Hero_Is_Refused()
    {
        var sim = new SimProfile(new SimcProfile(new CharacterBuild { Hero = "Nobody" }, "actions=frost_bolt\n"), new SimSettings(1, 10, Seed: 1));
        var result = new SimResult(0, 0, 0, 0, new Dictionary<string, double>(), 1, 10);

        Assert.Throws<SimEngineException>(() => SimProfileReportRow.Of(sim.Format(), sim, result));
    }
}
