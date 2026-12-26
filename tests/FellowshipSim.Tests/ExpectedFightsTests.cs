using FellowshipSim.Core.Customization;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests;

public class ExpectedFightsTests
{
    [Theory]
    [InlineData("Rime", RankMeasure.Dps, 100, 2300, 35_500)]
    [InlineData("Mara", RankMeasure.Dps, 300, 5600, 88_800)]
    [InlineData("Helena", RankMeasure.Ehrps, 900, 3900, 11_800)]
    [InlineData("Xavian", RankMeasure.Ehrps, 2000, 6000, 20_000)]
    [InlineData("Sylvie", RankMeasure.Hps, 100, 200, 600)]
    public void A_Candidates_Fights_Come_From_The_Stages_Error_And_The_Heros_Deviation(string hero, RankMeasure measure, long first, long second, long third) =>
        Assert.Equal([first, second, third], RankOptions.StagesFor(measure).Select(s => ExpectedFights.OfCandidate(s, MeasuredFights.Of(hero, measure))));

    [Fact]
    public void Every_Hero_Has_One_Measure_For_Each_Way_It_Ranks()
    {
        foreach (var hero in GameHeroData.Heroes)
        {
            foreach (var measure in new[] { true, false }.Select(incoming => RankOptions.For(hero.Role, incoming).Measure).Distinct())
            {
                Assert.Single(MeasuredFights.All, f => f.Hero == hero.Name && f.Measure == measure);
            }
        }
        Assert.All(MeasuredFights.All, f => Assert.Contains(GameHeroData.Heroes, h => h.Name == f.Hero));
    }

    [Theory]
    [InlineData("Rime", 332_901)]
    [InlineData("Mara", 1_087_701)]
    [InlineData("Helena", 753_001)]
    [InlineData("Sylvie", 51_001)]
    public void Droptimizer_For_Every_Dungeon_Expects_The_Fights_Measured_Within_A_Fifth(string hero, long measured)
    {
        var build = RankingFixture.Profile(hero).Build;
        var settings = new SimSettings(1000, 300);
        var drops = DropCandidates.For(build, DungeonRun.Default, GearItem.DungeonsOf(hero), null, 1, new Dictionary<Modifier, double>());
        var expected = ExpectedFights.OfDroptimizer(build, settings, drops);
        Assert.InRange((double)expected / measured, 0.8, 1.2);
        Assert.Equal(expected - 11_000, ExpectedFights.OfDroptimizer(build, settings with { TargetError = 0.1 }, drops));
        var measure = DroptimizerRun.OptionsFor(hero, settings).Measure;
        Assert.Equal(expected - 37 * ExpectedFights.OfCandidate(ModifierValues.StageFor(measure), MeasuredFights.Of(hero, measure)),
            ExpectedFights.OfDroptimizer(build, settings, drops with { ChangesCapacity = false }));
    }

    [Theory]
    [InlineData("Rime", RankMeasure.Dps, 60, 9.5)]
    [InlineData("Rime", RankMeasure.Dps, 90, 8.2)]
    [InlineData("Rime", RankMeasure.Dps, 300, 4.8)]
    [InlineData("Helena", RankMeasure.Ehrps, 10, 54.7)]
    [InlineData("Sylvie", RankMeasure.Hps, 1620, 8.8)]
    public void A_Heros_Deviation_Is_The_Measured_One_Of_The_Fights_Length(string hero, RankMeasure measure, double seconds, double percent) =>
        Assert.Equal(percent, MeasuredFights.Of(hero, measure).DeviationPercentAt(seconds), 9);

    [Fact]
    public void Droptimizer_For_Rimes_Gear_With_3_Tempers_In_60_Second_Fights_Expects_The_210_Seconds_Measured_At_4_Threads_Within_A_Fifth()
    {
        var build = RankingFixture.Profile("Rime").Build;
        build.WearGear(build.Gear.Select(p => p with { Tempers = Math.Min(p.Tempers, 3) }));
        var drops = DropCandidates.For(build, DungeonRun.Default, GearItem.DungeonsOf("Rime"), null, 1, new Dictionary<Modifier, double>());
        var fights = ExpectedFights.OfDroptimizer(build, new SimSettings(1000, 60), drops);
        Assert.InRange(CandidateLimits.Desktop.Minutes("Rime", RankMeasure.Dps, fights, threads: 4, seconds: 60) * 60 / 210, 0.8, 1.2);
    }

    [Theory]
    [InlineData("Rime", 335_800)]
    [InlineData("Helena", 397_080)]
    public void A_Customization_Round_Expects_The_Mean_Fights_Of_The_Rounds_Measured_Within_A_Fifth(string hero, long measured)
    {
        var expected = ExpectedFights.OfCustomizationRound(RankingFixture.Profile(hero).Build, new SimSettings(1000, 300), CustomizationOptions.Every);
        Assert.InRange((double)expected / measured, 0.8, 1.2);
    }

    [Fact]
    public void A_Bag_Expects_At_Most_Its_Candidates_Or_The_Limit_And_The_Most_Survivors_Of_Each_Stage()
    {
        var build = RankingFixture.Profile("Rime").Build;
        var settings = new SimSettings(1000, 300);
        foreach (var neck in GearItem.Of("Rime").Where(i => i.Kind == GearKind.Neck)) build.AddToBag(new BagItem(neck.Id, 8));
        BagSelection Selection() => BagPicks.Every.SelectionOf(build, 1);
        Assert.Equal(17 * 100 + 17 * 2200 + 17 * 33_200 + 11_000, ExpectedFights.MostOfBag(build, settings, Selection(), 18_000));
        Assert.Equal(6 * 100 + 6 * 2200 + 6 * 33_200 + 6_000, ExpectedFights.MostOfBag(build, settings, Selection(), 5));

        var legendary = build.Gear.Single(p => GearItem.Find("Rime", p.ItemId)!.Legendary);
        var item = GearItem.Of("Rime").First(i => i.Kind == GearSlots.Kind(legendary.Slot) && !i.Legendary);
        build.AddToBag(new BagItem(item.Id, 8));
        var values = (ModifierValues.Changes(build).Count + 1) * 2300;
        Assert.Equal(values + 6 * 100 + 6 * 2200 + 6 * 33_200 + 6_000, ExpectedFights.MostOfBag(build, settings, Selection(), 5));
    }

    [Theory]
    [InlineData("Sylvie", 40_012, 52.1)]
    [InlineData("Vigour", 39_712, 70.5)]
    public void A_Healers_Droptimizer_Run_Expects_The_Time_Measured_At_4_Threads_Within_A_Fifth(string hero, long fights, double seconds) =>
        Assert.InRange(CandidateLimits.Desktop.Minutes(hero, RankMeasure.Hps, fights, threads: 4, seconds: 300) * 60 / seconds, 0.8, 1.2);

    [Fact]
    public void The_Expected_Time_Is_10_Minutes_For_The_Limits_First_Stage_At_8_Threads_And_300_Seconds()
    {
        var limits = CandidateLimits.Desktop;
        var fights = limits.Ehrps * ExpectedFights.OfCandidate(RankOptions.EhrpsStages[0], MeasuredFights.ReferenceOf(RankMeasure.Ehrps));
        Assert.Equal(10, limits.Minutes("Helena", RankMeasure.Ehrps, fights, threads: 8, seconds: 300), 9);
        Assert.Equal(5, limits.Minutes("Helena", RankMeasure.Ehrps, fights, threads: 16, seconds: 300), 9);
        Assert.Equal(20, limits.Minutes("Helena", RankMeasure.Ehrps, fights, threads: 8, seconds: 600), 9);
        Assert.Equal(limits.Minutes("Rime", RankMeasure.Dps, 1000, 8, 300) * 2800 / 800, limits.Minutes("Ardeos", RankMeasure.Dps, 1000, 8, 300), 9);
    }
}
