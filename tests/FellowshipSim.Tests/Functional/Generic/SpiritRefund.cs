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
        var f = StepFights.Of(hero, spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.FillResources();

        f.Cast(spender);

        using var check = new Checks(f);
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
        var f = StepFights.Of(hero);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.FillResources();
        f.Set(Hero.SpiritPoints, 0);

        f.Cast(spender);
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(Hero.RisingSpirit));
        check.Equal(spiritPoints, f.Amount(Hero.SpiritPoints));
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast", "Winter Orbs")]
    [InlineData("Ardeos", "Detonate", "Cinders")]
    [InlineData("Mara", "Queen's Fang", "Combo Points")]
    [InlineData("Tariq", "Skull Crusher", "Fury")]
    public void A_Spirit_Refund_Gives_The_Spent_Resource_Back(string hero, string spender, string resource)
    {
        var f = StepFights.Of(hero);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.FillResources();
        double full = f.Amount(resource);

        f.Cast(spender);
        f.Wait(0.5);

        using var check = new Checks(f);
        check.True(f.Spends(resource).Count > 0, $"{spender} spent {resource}");
        check.Equal(full, f.Amount(resource));
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Elarion_The_Spent_Focus_Back()
    {
        var f = StepFights.Of("Elarion");
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.Set(f.Resource("Focus"), 30);

        f.Cast("Highwind Arrow");
        f.Wait(0.5);

        Assert.Equal(30 + 5.0 * f.Seconds(), f.Amount("Focus"), 1e-9);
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
        var f = StepFights.Of(hero);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.FillResources();

        f.Cast(spender);
        f.Wait(0.5);

        Assert.Equal(100, f.Amount(Hero.SpiritPoints));
    }
}
