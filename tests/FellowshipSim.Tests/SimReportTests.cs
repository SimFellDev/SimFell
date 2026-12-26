using FellowshipSim.Core.APL;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class SimReportTests
{
    private const int Seconds = 60;
    private const int Fights = 50;

    private static MonteCarloResult Run(int targets = 1, bool rollTypicalFight = false) =>
        new MonteCarloSimulator(new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, CritRating = 400 },
                AplParser.ParseScript("actions=bursting_ice\nactions+=/frost_bolt"))
            .Run(SimTime.FromSeconds(Seconds), Fights, targets, degreeOfParallelism: 2, rollTypicalFight: rollTypicalFight);

    [Fact]
    public void The_Reports_Data_Has_The_Overrides_And_None_Without_Them()
    {
        var result = new Engine.SimResult(100, 90, 110, 1, new Dictionary<string, double>(), 10, 300);
        var overridden = result with { Overrides = [new Engine.AppliedOverride("override.ability.frost_bolt.coefficient", "Frost Bolt", "coefficient", 2.017, 2.2)] };

        Assert.Contains("\"overrides\":[{\"line\":\"override.ability.frost_bolt.coefficient\",\"record\":\"Frost Bolt\",\"value\":\"coefficient\",\"default\":2.017,\"amount\":2.2}]",
            Reports.SimReportData.Of("Sim", "Rime", "", overridden).ToJson());
        Assert.DoesNotContain("overrides", Reports.SimReportData.Of("Sim", "Rime", "", result).ToJson());
    }

    [Fact]
    public void The_Timeline_Ends_At_The_Mean_Damage_Inside_Its_Band()
    {
        var result = Run();
        var timeline = result.Timeline!;
        Assert.Equal(Seconds, timeline.Damage.Count);
        Assert.Equal(result.TotalMeanDamage, timeline.Damage[^1], result.TotalMeanDamage * 1e-9);
        for (var s = 0; s < Seconds; s++)
        {
            Assert.True(timeline.DamageLow[s] <= timeline.DamageHigh[s]);
            Assert.True(timeline.DpsLow[s] <= timeline.DpsHigh[s]);
        }
        var slack = timeline.Damage[^1] * 0.001;
        Assert.InRange(timeline.Damage[^1], timeline.DamageLow[^1] - slack, timeline.DamageHigh[^1] + slack);
        Assert.Equal((timeline.Damage[^1] - timeline.Damage[^11]) / timeline.RollingSeconds, timeline.Dps[^1], 6);
    }

    [Fact]
    public void Each_Source_Adds_Up_To_The_Fights_Damage()
    {
        var result = Run();
        Assert.Equal(result.TotalMeanDamage, result.Abilities.Sum(a => a.Damage), result.TotalMeanDamage * 1e-9);
        var bolt = result.Abilities.Single(a => a.Name == "Frost Bolt");
        Assert.True(bolt.Casts > 0 && bolt.Hits >= bolt.Casts - 1);
        Assert.InRange(bolt.CritChance, 0.05, 1.0);
        Assert.Equal(bolt.Damage / bolt.Hits, bolt.AverageHit, 6);
        Assert.Equal(bolt.Damage / Seconds, bolt.Dps, 6);
    }

    [Fact]
    public void The_Cast_Sequence_Is_One_Fights_Casts_In_Order()
    {
        var result = Run();
        var casts = result.Casts;
        Assert.NotEmpty(casts);
        for (var i = 1; i < casts.Count; i++) Assert.True(casts[i].Time >= casts[i - 1].Time);
        Assert.InRange(casts[^1].Time, 0, Seconds);
        Assert.Contains(casts, c => c.Name == "Frost Bolt" && c.Id > 0);
        Assert.Contains(casts, c => c.Name == BurstingIce.Debuff.Name || c.Name == "Bursting Ice");
        var meanCasts = result.Abilities.Sum(a => a.Casts);
        Assert.InRange(casts.Count, meanCasts * 0.8, meanCasts * 1.2 + 2);
    }

    [Fact]
    public void The_Hits_Are_The_Typical_Fights_Hits_In_Order()
    {
        var result = Run(rollTypicalFight: true);
        var hits = result.Hits;
        Assert.NotEmpty(hits);
        for (var i = 1; i < hits.Count; i++) Assert.True(hits[i].Time >= hits[i - 1].Time);
        Assert.InRange(hits[^1].Time, 0, Seconds);
        Assert.Contains(hits, h => h.Crit);
        Assert.Contains(hits, h => !h.Crit);
        Assert.All(hits, h => Assert.True(h.Amount > 0));
        var bolts = result.Casts.Count(c => c.Name == "Frost Bolt");
        Assert.InRange(hits.Count(h => h.Name == "Frost Bolt"), bolts - 1, bolts);
    }

    [Fact]
    public void Spirit_Climbs_Each_Second_Up_To_Its_Most()
    {
        var result = new MonteCarloSimulator(new CharacterBuild { Hero = "Rime", PrimaryStat = 1000, CritRating = 400 },
                AplParser.ParseScript("actions=bursting_ice\nactions+=/frost_bolt"))
            .Run(SimTime.FromSeconds(Seconds), Fights, degreeOfParallelism: 2, fight: new FightOptions(StartingSpirit: 40));
        var spirit = result.Spirit!;
        Assert.Equal(100, spirit.Max);
        Assert.Equal(Seconds, spirit.Mean.Count);
        Assert.Equal(Seconds, spirit.Typical.Count);
        Assert.Equal(40, spirit.Typical[0]);
        for (var s = 1; s < Seconds; s++) Assert.True(spirit.Typical[s] >= spirit.Typical[s - 1]);
        Assert.All(spirit.Mean, v => Assert.InRange(v, 40, 100));
        Assert.True(spirit.Mean[^1] >= 40 + (Seconds - 3) / Hero.SpiritPointRegenSeconds);
    }

    [Fact]
    public void Buffs_And_Debuffs_Report_Their_Uptime_And_Applications()
    {
        var result = Run();
        var embrace = result.Buffs.Single(b => b.Name == BurstingIce.WintersEmbrace.Name && !b.OnTarget);
        var debuff = result.Buffs.Single(b => b.Name == BurstingIce.Debuff.Name && b.OnTarget);
        Assert.InRange(debuff.Uptime, 0.2, 0.45);
        Assert.InRange(debuff.Applications, 4, 7);
        Assert.InRange(debuff.AverageDuration, 2.5, 3.5);
        Assert.InRange(embrace.Uptime, 0.2, 0.45);
        Assert.True(debuff.AverageGap > 5);
        var spans = debuff.Spans!;
        Assert.True(spans.Count >= 2 && spans.Count % 2 == 0);
        for (var i = 1; i < spans.Count; i++) Assert.True(spans[i] >= spans[i - 1]);
        Assert.InRange(spans[^1], 0, Seconds);
        var covered = Enumerable.Range(0, spans.Count / 2).Sum(i => spans[2 * i + 1] - spans[2 * i]);
        Assert.InRange(covered / Seconds, debuff.Uptime - 0.1, debuff.Uptime + 0.1);
        Assert.True(result.Buffs.TakeWhile(b => !b.OnTarget).Count() + result.Buffs.SkipWhile(b => !b.OnTarget).Count() == result.Buffs.Count);
        Assert.DoesNotContain(result.Buffs.SkipWhile(b => !b.OnTarget), b => !b.OnTarget);
    }
}
