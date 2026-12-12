using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Tests.Functional;

public class SigilKindling
{
    private const string Burn = "Kindling";

    private static StepDriver Fight(string hero, int rank = 1, double haste = 0, double crit = 0, double expertise = 0, int enemies = 1,
        int procs = 1)
    {
        var fight = StepFights.Of(hero, haste: haste, crit: crit, expertise: expertise, enemies: enemies,
            augmentations: [new(Kindling.SigilId, rank)]).WithoutDamageSpread();
        var rolls = 0;
        fight.ForceProcs(key => key == Kindling.ProcKey ? rolls++ < procs : null);
        return fight;
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.69, 1.04)]
    [InlineData("Rime", "Frost Bolt", 2, 1.26, 1.04)]
    [InlineData("Rime", "Frost Bolt", 3, 1.83, 1.04)]
    [InlineData("Rime", "Frost Bolt", 4, 2.40, 1.04)]
    [InlineData("Ardeos", "Infernal Wave", 4, 2.40, 1.1)]
    [InlineData("Elarion", "Focused Shot", 4, 2.40, 1.08)]
    [InlineData("Gunde", "Double Strike", 4, 2.40, 1.0)]
    [InlineData("Mara", "Skittering Blades", 4, 2.40, 1.04)]
    [InlineData("Tariq", "Heavy Strike", 4, 2.40, 1.0)]
    public void A_Kindling_Tick_Deals_A_Share_Of_Main_Stat(string hero, string ability, int rank, double coefficient, double balancing)
    {
        var fight = Fight(hero, rank);
        fight.FillResources();

        fight.Cast(ability);
        fight.Wait(12);

        AssertRatio(coefficient * balancing, fight.Damage(Burn)[0].Value / fight.MainStat());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Kindling_Ticks_Every_1_5_Hasted_Seconds_For_9_Seconds(double haste)
    {
        var fight = Fight("Rime", haste: haste);

        fight.Cast("Frost Bolt");
        fight.Wait(12);

        var lit = fight.Damage("Frost Bolt")[0].Time.TotalSeconds;
        var period = 1.5 / (1 + haste);
        var ticks = fight.Damage(Burn);

        using var check = new Checks(fight);
        check.Equal(FullTicks(9, period) + PartialTick(9, period, 0.1), ticks.Count);
        for (var i = 0; i < FullTicks(9, period); i++)
        {
            check.Equal(lit + (i + 1) * period, ticks[i].Time.TotalSeconds, 0.05, what: $"tick {i + 1}");
        }
        check.Equal(lit + 9, ticks[^1].Time.TotalSeconds, 0.05, what: "the last tick");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Kindling_Deals_9_Seconds_Of_Ticks(double haste)
    {
        var fight = Fight("Rime", haste: haste);

        fight.Cast("Frost Bolt");
        fight.Wait(12);

        var ticks = fight.Damage(Burn);

        AssertRatio(9 / (1.5 / (1 + haste)), ticks.Sum(tick => tick.Value) / ticks[0].Value);
    }

    [Fact]
    public void Kindling_Deals_6_Ticks_Of_69_Percent_Main_Stat()
    {
        var fight = Fight("Rime");

        fight.Cast("Frost Bolt");
        fight.Wait(12);

        AssertRatio(6 * 0.69 * 1.04, fight.Damage(Burn).Sum(tick => tick.Value) / fight.MainStat());
    }

    [Fact]
    public void Kindling_Ticks_Can_Crit()
    {
        var fight = Fight("Rime", crit: 0.3);

        fight.Cast("Frost Bolt");
        fight.Wait(12);

        Assert.NotEmpty(fight.Damage(Burn));
        Assert.All(fight.Damage(Burn), tick => Assert.Equal(0.3, tick.CritChance, 1e-9));
    }

    [Fact]
    public void Kindling_Ticks_Gain_From_Expertise()
    {
        double FirstTick(double expertise)
        {
            var fight = Fight("Rime", expertise: expertise);

            fight.Cast("Frost Bolt");
            fight.Wait(4);

            return fight.Damage(Burn)[0].Value;
        }

        AssertRatio(1.1, FirstTick(expertise: 0.1) / FirstTick(expertise: 0));
    }

    [Fact]
    public void A_New_Kindling_Restarts_The_Burn_And_Keeps_Its_Rhythm()
    {
        var fight = Fight("Rime", procs: 2);

        fight.Cast("Frost Bolt");
        fight.Cast("Frost Bolt");
        fight.Wait(12);

        var bolts = fight.Damage("Frost Bolt");
        var first = bolts[0].Time.TotalSeconds;
        var second = bolts[1].Time.TotalSeconds;
        var ticks = fight.Damage(Burn);

        using var check = new Checks(fight);
        check.Equal(FullTicks(second + 9 - first, 1.5), ticks.Count);
        for (var i = 0; i < ticks.Count; i++)
        {
            check.Equal(first + (i + 1) * 1.5, ticks[i].Time.TotalSeconds, 0.05, what: $"tick {i + 1}");
        }
        check.Equal(second + 9, ticks[^1].Time.TotalSeconds, 0.05, what: "the last tick");
    }

    [Fact]
    public void Each_Enemy_Burns_On_Its_Own()
    {
        var fight = Fight("Rime", enemies: 2, procs: 2);

        fight.Cast("Frost Bolt", target: fight.Enemies()[0]);
        fight.Cast("Frost Bolt", target: fight.Enemies()[1]);
        fight.Wait(12);

        Assert.Equal(2, fight.FirstHitOnEachEnemy(Burn).Count);
    }
}
