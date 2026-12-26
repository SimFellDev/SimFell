using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Simc;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

public class DropTempersTests
{
    private const string Rime = "rime=\"x\"\n";

    [Fact]
    public void The_Setting_Round_Trips_And_Is_Written_When_It_Differs_From_Max()
    {
        var sim = SimProfile.Parse(Rime + "drop_tempers=4\n");
        Assert.Equal(4, sim.Settings.DropTempers);
        Assert.Contains("drop_tempers=4", sim.Format());
        Assert.Equal(sim.Settings, SimProfile.Parse(sim.Format()).Settings);
        Assert.Contains(SimProfile.DropTempers, new SimProfile(sim.Profile, sim.Settings).SettingKeys);

        foreach (var text in new[] { Rime, Rime + "drop_tempers=max\n" })
        {
            Assert.Null(SimProfile.Parse(text).Settings.DropTempers);
            Assert.DoesNotContain("drop_tempers", SimProfile.Parse(text).Format());
        }
        Assert.Throws<SimcLineException>(() => SimProfile.Parse(Rime + "drop_tempers=-1\n"));
        Assert.Throws<SimcLineException>(() => SimProfile.Parse(Rime + "drop_tempers=most\n"));
    }

    [Fact]
    public void The_Sim_Page_Keeps_The_Setting_In_Its_Profile()
    {
        var state = new SimPageState();
        Assert.True(state.LoadSim(SimProfile.Parse(Rime + "drop_tempers=0\n").Format()));
        Assert.Equal(0, state.DropTempers);
        Assert.Equal(0, SimProfile.Parse(state.SimProfileText(state.Build, "")).Settings.DropTempers);
        state.LoadSim(SimProfile.Parse(Rime).Format());
        Assert.Null(state.DropTempers);
    }

    [Theory]
    [InlineData("drop_t", "drop_tempers")]
    [InlineData("drop_tempers=m", "max")]
    public void The_Key_And_Its_Word_Complete_In_A_Profile(string typed, string completed)
    {
        var text = Rime + typed;
        Assert.Contains(new SimcLanguage().Complete(null, text, text.Length, always: true)!.Items, i => i.Text == completed);
    }
}
