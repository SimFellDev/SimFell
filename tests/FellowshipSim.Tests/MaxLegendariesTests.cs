using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Simc;
using FellowshipSim.UI.Pages;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.Tests;

public class MaxLegendariesTests
{
    private const string OneLegendary = "rime=\"x\"\nlegendary=frostwyrms_spite,id=5899\nhead=harbinger_of_winter_helm,id=5899,tempers=0\n";

    private static readonly string TwoLegendaries = OneLegendary + ChestLines();

    private static string ChestLines()
    {
        var build = SimcProfile.Parse("rime=\"x\"\n").Build;
        build.WearGear([new GearPiece(GearSlot.Chest, 5898, 0)]);
        return string.Join('\n', new SimcProfile(build, "").Format().Split('\n').Where(l => l.StartsWith("legendary=") || l.StartsWith("chest="))) + "\n";
    }

    [Fact]
    public void Two_Legendaries_Are_One_Problem_With_The_Count_And_The_Limit_At_The_Default()
    {
        var exception = Assert.Throws<SimcLineException>(() => SimProfile.Parse(TwoLegendaries));
        Assert.Contains("the build has 2, and max_legendaries is 1", exception.Message);

        var problem = Assert.Single(SimProfile.Problems(TwoLegendaries));
        Assert.Equal(TwoLegendaries.Split('\n').ToList().FindIndex(l => l.StartsWith("chest=")) + 1, problem.Line);
        Assert.Empty(SimProfile.Problems(OneLegendary));
        Assert.Empty(SimProfile.Problems(TwoLegendaries + "max_legendaries=2\n"));
    }

    [Fact]
    public void The_Setting_Round_Trips_And_Is_Written_When_It_Differs_From_1()
    {
        var sim = SimProfile.Parse(TwoLegendaries + "max_legendaries=2\n");
        Assert.Equal(2, sim.Settings.MaxLegendaries);
        Assert.Contains("max_legendaries=2", sim.Format());
        var read = SimProfile.Parse(sim.Format());
        Assert.Equal(sim.Settings, read.Settings);
        Assert.Equal(sim.Format(), read.Format());
        Assert.Contains(SimProfile.MaxLegendaries, new SimProfile(sim.Profile, sim.Settings).SettingKeys);

        var one = SimProfile.Parse(OneLegendary + "max_legendaries=1\n");
        Assert.DoesNotContain("max_legendaries", one.Format());
        Assert.Throws<SimcLineException>(() => SimProfile.Parse(OneLegendary + "max_legendaries=0\n"));
    }

    [Fact]
    public void The_Sim_Page_Keeps_The_Setting_For_Its_Editor_And_Its_Profile()
    {
        var text = SimProfile.Parse(TwoLegendaries + "max_legendaries=2\n").Format();
        var state = new SimPageState();
        Assert.True(state.LoadSim(text), state.ImportStatus.Text);
        Assert.Equal(2, state.MaxLegendaries);
        Assert.Equal(2, state.Editor.MaxLegendaries);
        Assert.Equal(2, SimProfile.Parse(state.SimProfileText(state.Build, "")).Settings.MaxLegendaries);
        state.UseLines("deaths=false", SimPageState.IncomingKeys);
        Assert.False(state.Deaths);

        state.LoadSim(SimProfile.Parse(OneLegendary).Format());
        Assert.Equal(1, state.MaxLegendaries);
        Assert.Equal(1, state.Editor.MaxLegendaries);
    }

    [Fact]
    public void The_Key_Completes_In_A_Profile()
    {
        var text = OneLegendary + "max_l";
        var list = new SimcLanguage().Complete(null, text, text.Length, always: true)!;
        Assert.Contains(list.Items, i => i.Text == "max_legendaries");
    }
}
