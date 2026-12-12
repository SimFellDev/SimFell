using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class SpiritRefund
{
    [Theory]
    [InlineData("Rime", "Glacial Blast")]
    [InlineData("Ardeos", "Detonate")]
    [InlineData("Elarion", "Highwind Arrow")]
    [InlineData("Gunde", "Rupture")]
    [InlineData("Mara", "Queen's Fang")]
    [InlineData("Tariq", "Skull Crusher")]
    public void The_Chance_Is_Spirit_Over_1_Plus_Spirit(string hero, string spender)
    {
        var fight = StepFights.Of(hero, spirit: 0.2);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.FillResources();

        fight.Cast(spender);

        using var check = new Checks(fight);
        check.True(procs.ChancesOf(Hero.SpiritRefundProc).Count > 0, "the spender rolled a Spirit Refund");
        check.True(procs.ChancesOf(Hero.SpiritRefundProc).All(chance => Math.Abs(chance - 0.2 / (1 + 0.2)) < 1e-9), "every roll at 0.2 / 1.2");
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast", 2)]
    [InlineData("Ardeos", "Detonate", 1)]
    [InlineData("Elarion", "Highwind Arrow", 1)]
    [InlineData("Gunde", "Rupture", 1)]
    [InlineData("Mara", "Queen's Fang", 1)]
    [InlineData("Tariq", "Skull Crusher", 1)]
    public void A_Spirit_Refund_Gives_A_Rising_Spirit_Stack_And_Spirit_Points(string hero, string spender, int spiritPoints)
    {
        var fight = StepFights.Of(hero);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.FillResources();
        fight.Set(Hero.SpiritPoints, 0);

        fight.Cast(spender);
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(1, fight.Stacks(Hero.RisingSpirit));
        check.Equal(spiritPoints, fight.Amount(Hero.SpiritPoints));
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast", "Winter Orbs")]
    [InlineData("Ardeos", "Detonate", "Cinders")]
    [InlineData("Mara", "Queen's Fang", "Combo Points")]
    [InlineData("Tariq", "Skull Crusher", "Fury")]
    public void A_Spirit_Refund_Gives_The_Spent_Resource_Back(string hero, string spender, string resource)
    {
        var fight = StepFights.Of(hero);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.FillResources();
        var full = fight.Amount(resource);

        fight.Cast(spender);
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.True(fight.Spends(resource).Count > 0, $"{spender} spent {resource}");
        check.Equal(full, fight.Amount(resource));
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Elarion_The_Spent_Focus_Back()
    {
        var fight = StepFights.Of("Elarion");
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Set(fight.Resource("Focus"), 30);

        fight.Cast("Highwind Arrow");
        fight.Wait(0.5);

        Assert.Equal(30 + 5.0 * fight.Seconds(), fight.Amount("Focus"), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast")]
    [InlineData("Ardeos", "Detonate")]
    [InlineData("Elarion", "Highwind Arrow")]
    [InlineData("Gunde", "Rupture")]
    [InlineData("Mara", "Queen's Fang")]
    [InlineData("Tariq", "Skull Crusher")]
    public void Spirit_Points_Stop_At_100(string hero, string spender)
    {
        var fight = StepFights.Of(hero);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.FillResources();

        fight.Cast(spender);
        fight.Wait(0.5);

        Assert.Equal(100, fight.Amount(Hero.SpiritPoints));
    }
}
