using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class RisingSpirit
{
    [Theory]
    [InlineData("Rime", 1)]
    [InlineData("Rime", 5)]
    [InlineData("Ardeos", 1)]
    [InlineData("Ardeos", 5)]
    [InlineData("Elarion", 1)]
    [InlineData("Elarion", 5)]
    [InlineData("Gunde", 1)]
    [InlineData("Gunde", 5)]
    [InlineData("Mara", 1)]
    [InlineData("Mara", 5)]
    [InlineData("Tariq", 1)]
    [InlineData("Tariq", 5)]
    public void Each_Rising_Spirit_Stack_Gives_5_Percent_Main_Stat(string hero, int stacks)
    {
        var fight = StepFights.Of(hero);
        var plainMainStat = fight.MainStat();

        fight.Apply(Hero.RisingSpirit, stacks: stacks);

        AssertRatio(1 + 0.05 * stacks, fight.MainStat() / plainMainStat);
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast")]
    [InlineData("Ardeos", "Detonate")]
    [InlineData("Elarion", "Highwind Arrow")]
    [InlineData("Gunde", "Rupture")]
    [InlineData("Mara", "Queen's Fang")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Rising_Spirit_Stops_At_10_Stacks(string hero, string spender)
    {
        var fight = StepFights.Of(hero);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        var plainMainStat = fight.MainStat();
        fight.FillResources();
        fight.Apply(Hero.RisingSpirit, stacks: 10);

        fight.Cast(spender);
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.True(procs.ChancesOf(Hero.SpiritRefundProc).Count > 0, "a Spirit Refund");
        check.Equal(10, fight.Stacks(Hero.RisingSpirit));
        check.Ratio(1.5, fight.MainStat() / plainMainStat);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Rising_Spirit_Lasts_10_Seconds(string hero)
    {
        var fight = StepFights.Of(hero);

        fight.Apply(Hero.RisingSpirit);

        fight.WaitUntil(10 - 0.1);
        Assert.True(fight.Has(Hero.RisingSpirit));
        fight.WaitUntil(10 + 0.1);
        Assert.False(fight.Has(Hero.RisingSpirit));
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast")]
    [InlineData("Ardeos", "Detonate")]
    [InlineData("Elarion", "Highwind Arrow")]
    [InlineData("Gunde", "Rupture")]
    [InlineData("Mara", "Queen's Fang")]
    [InlineData("Tariq", "Skull Crusher")]
    public void A_Further_Spirit_Refund_Adds_2_Seconds_To_Rising_Spirit(string hero, string spender)
    {
        var fight = StepFights.Of(hero);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Apply(Hero.RisingSpirit);

        fight.WaitUntil(4);
        fight.FillResources();
        fight.Cast(spender);

        using var check = new Checks(fight);
        fight.WaitUntil(12 - 0.1);
        check.Equal(2, fight.Stacks(Hero.RisingSpirit));
        fight.WaitUntil(12 + 0.1);
        check.False(fight.Has(Hero.RisingSpirit));
    }

    [Theory]
    [InlineData("Rime", "Ice Comet")]
    [InlineData("Ardeos", "Detonate")]
    [InlineData("Elarion", "Celestial Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Queen's Fang")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Rising_Spirit_Lasts_At_Most_20_Seconds(string hero, string spender)
    {
        var fight = StepFights.Of(hero);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.FillResources();
        fight.Cast(spender);
        var firstCast = fight.CompletedAt(spender);
        while (fight.Now.TotalSeconds < firstCast + 19)
        {
            fight.FillResources();
            fight.CastWhenReady(spender);
        }

        using var check = new Checks(fight);
        fight.WaitUntil(firstCast + 20 - 0.1);
        check.True(fight.Has(Hero.RisingSpirit));
        fight.WaitUntil(firstCast + 20 + 0.1);
        check.False(fight.Has(Hero.RisingSpirit));
    }
}
