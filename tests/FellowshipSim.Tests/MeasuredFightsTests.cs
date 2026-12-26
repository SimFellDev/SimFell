using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class MeasuredFightsTests
{
    [Fact]
    public void Every_Hero_Has_One_Measure_For_Each_Way_It_Ranks()
    {
        foreach (var hero in GameHeroData.Heroes)
        {
            foreach (var focus in new[] { true, false }.SelectMany(incoming => RankFocus.AllOf(hero.Role, incoming)).Distinct())
            {
                Assert.Single(MeasuredFights.All, f => f.Hero == hero.Name && f.Focus == focus);
            }
        }
        Assert.All(MeasuredFights.All, f => Assert.Contains(GameHeroData.Heroes, h => h.Name == f.Hero));
    }

    [Theory]
    [InlineData("Rime", RankMeasure.Dps, 60, 9.5)]
    [InlineData("Rime", RankMeasure.Dps, 90, 8.2)]
    [InlineData("Rime", RankMeasure.Dps, 300, 4.8)]
    [InlineData("Helena", RankMeasure.Ehrps, 10, 54.7)]
    [InlineData("Sylvie", RankMeasure.Hps, 1620, 8.8)]
    public void A_Heros_Deviation_Is_The_Measured_One_Of_The_Fights_Length(string hero, RankMeasure measure, double seconds, double percent) =>
        Assert.Equal(percent, MeasuredFights.Of(hero, RankFocus.OfSaved(measure, null)).DeviationPercentAt(seconds), 9);

    [Fact]
    public void The_Worn_Build_Has_Six_Times_The_First_Fights_Of_36_Modifier_Values()
    {
        var stage = ModifierValues.StageFor("Rime", new RankFocus(RankMeasure.Dps), 300, 36);
        Assert.Equal(6.0, (double)stage.WornBlock(36) / stage.FirstFights, 0.05);
    }
}
