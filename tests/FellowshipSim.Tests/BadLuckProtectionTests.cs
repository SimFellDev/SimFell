using System.Diagnostics;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests;

public class BadLuckProtectionTests
{
    [Fact]
    public void The_Step_Of_A_35_Percent_Proc_Is_15_8_Percent()
    {
        Assert.Equal(0.158, BadLuckProtection.StepFor(0.35), 3);
        Assert.Equal(0.35, BadLuckProtection.AverageChance(BadLuckProtection.StepFor(0.35)), 6);
        Assert.Equal(1.0, BadLuckProtection.AverageChance(1.0), 6);
    }

    [Fact]
    public void Each_Key_Procs_At_Its_Average_And_Never_Misses_Past_A_Full_Chance()
    {
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Tariq", PrimaryStat = 1000 });
        var ctx = new SimulationContext(hero);
        ctx.Rng.Seed(1);
        hero.ResetForIteration();
        var step = BadLuckProtection.StepFor(0.35);
        var procs = new Dictionary<string, int> { ["a"] = 0, ["b"] = 0 };
        var misses = new Dictionary<string, int> { ["a"] = 0, ["b"] = 0 };
        var rolled = new Dictionary<string, BadLuckProc> { ["a"] = new(ProcKey.Of("a")), ["b"] = new(ProcKey.Of("b")) };
        const int Rolls = 20000;
        for (var i = 0; i < Rolls; i++)
        {
            foreach (var key in i % 3 == 0 ? new[] { "a" } : new[] { "b" })
            {
                if (hero.RollBadLuckProc(ctx, rolled[key], step))
                {
                    procs[key]++;
                    misses[key] = 0;
                }
                else
                {
                    Assert.True(++misses[key] < 7, $"{key} missed {misses[key]} times in a row");
                }
            }
        }
        Assert.InRange(procs["a"] / (Rolls / 3.0), 0.33, 0.37);
        Assert.InRange(procs["b"] / (Rolls * 2 / 3.0), 0.33, 0.37);
    }

    [Theory]
    [InlineData(0.35, 0.157983098125747)]
    [InlineData(0.0, 0.0)]
    [InlineData(-1.0, 0.0)]
    [InlineData(1.0, 1.0)]
    [InlineData(1e9, 1.0)]
    public void A_Step_Is_The_Same_To_The_Last_Bit(double average, double step) =>
        Assert.Equal(BitConverter.DoubleToInt64Bits(step), BitConverter.DoubleToInt64Bits(BadLuckProtection.StepFor(average)));

    [Theory]
    [InlineData(0.002)]
    [InlineData(0.001)]
    [InlineData(0.000999)]
    [InlineData(0.0001)]
    public void The_Step_Of_A_Small_Average_Procs_At_That_Average_To_1_In_1000(double average) =>
        Assert.InRange(BadLuckProtection.AverageChance(BadLuckProtection.StepFor(average)) / average, 0.999, 1.001);

    [Fact]
    public void The_Closed_Form_And_The_Search_Agree_To_1_In_1000_At_Their_Limit()
    {
        var searched = BadLuckProtection.StepFor(BadLuckProtection.SmallestSearchedAverage);
        var closed = BadLuckProtection.StepFor(Math.BitDecrement(BadLuckProtection.SmallestSearchedAverage));
        Assert.InRange(closed / searched, 0.999, 1.001);
    }

    [Fact]
    public void A_Tiny_Average_Has_Its_Step_At_Once()
    {
        var began = Stopwatch.GetTimestamp();
        Assert.All(new[] { 0.0011, 1e-6, 1e-12, 1e-300, double.Epsilon }, average => Assert.InRange(BadLuckProtection.StepFor(average), 0.0, average));
        Assert.True(Stopwatch.GetElapsedTime(began) < TimeSpan.FromSeconds(1));
    }
}
