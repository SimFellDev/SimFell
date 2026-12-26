using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Tests;

public class RunMeasuresTests
{
    private static MonteCarloSimulator Simulator(string hero, out FightOptions fight)
    {
        var profile = RankingFixture.Profile(hero);
        fight = new SimSettings(1, 60, Seed: 1).FightFor(profile);
        return new MonteCarloSimulator(profile.Build, AplParser.ParseScript(profile.ActionList));
    }

    [Theory]
    [InlineData("Rime", RankMeasure.Dps)]
    [InlineData("Helena", RankMeasure.Ehrps)]
    [InlineData("Xavian", RankMeasure.Ehrps)]
    [InlineData("Sylvie", RankMeasure.Hps)]
    [InlineData("Aeona", RankMeasure.Hps)]
    public void The_Measures_Alone_Are_Equal_To_The_Last_Bit_To_Those_Of_A_Sim_With_Its_Whole_Report(string hero, RankMeasure measure)
    {
        var simulator = Simulator(hero, out var fight);
        var duration = SimTime.FromSeconds(60);
        var measures = simulator.RunMeasures(0, 100, duration, FightSeeds.Of(1), fight: fight);
        var whole = simulator.RunChunk(0, duration, int.MaxValue, FightSeeds.Of(1), fight: fight, targetError: 1);
        Assert.Equal(100, whole.Count);
        Assert.Equal(whole.FightDps, measures.Dps);
        Assert.Equal(whole.LengthSum, measures.Seconds);
        Assert.Equal(measure == RankMeasure.Ehrps, measures.Ehrps != null);
        Assert.Equal(measure == RankMeasure.Hps, measures.Hps != null);
        if (measure == RankMeasure.Hps) Assert.Equal(whole.Report.Health!.Series!.FightHps, measures.Hps);
        if (measure != RankMeasure.Ehrps) return;
        Assert.Equal(whole.ErrorMoments.Fights, measures.Ehrps!.Aggregate(new DpsMoments(), (moments, value) => moments.Merge(new DpsMoments(1, value, 0))));
        Assert.Equal(whole.ErrorMoments.UnmitigatedDamage, measures.UnmitigatedDamage, whole.ErrorMoments.UnmitigatedDamage * 1e-12);
        Assert.Equal(simulator.Run(duration, 100, seeds: FightSeeds.Of(1), degreeOfParallelism: 1, fight: fight).Dtps!.Dtps, measures.DamageTaken / measures.Seconds, 6);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Helena")]
    [InlineData("Sylvie")]
    public void A_Fight_Has_The_Same_Measures_On_Any_Worker_And_After_Any_Fight(string hero)
    {
        var simulator = Simulator(hero, out var fight);
        var duration = SimTime.FromSeconds(60);
        var together = simulator.RunMeasures(0, 6, duration, FightSeeds.Of(1), fight: fight);
        var apart = Simulator(hero, out _).RunMeasures(4, 2, duration, FightSeeds.Of(1), fight: fight);
        Assert.Equal(together.Dps[4..], apart.Dps);
        Assert.Equal(together.Ehrps?[4..], apart.Ehrps);
        Assert.Equal(together.Hps?[4..], apart.Hps);
    }
}
