using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Tests.Functional;

public class TariqResourceEconomy
{
    [Fact]
    public void A_Fight_Starts_With_No_Fury()
    {
        var f = StepFights.Tariq();

        Assert.Equal(0, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Fury_Does_Not_Drain_While_In_Combat()
    {
        var f = StepFights.Tariq();
        f.Set(Tariq.Fury, 50);

        f.Wait(30);

        Assert.Equal(50, f.Amount(Tariq.Fury));
    }

    [Theory]
    [InlineData("Wild Swing", 3)]
    [InlineData("Face Breaker", 7)]
    [InlineData("Heavy Strike", 12)]
    public void Generators_Give_Their_Fury(string ability, double fury)
    {
        var f = StepFights.Tariq();

        f.Cast(ability);

        using var check = new Checks(f);
        check.True(f.Gains("Fury").Select(gain => gain.Value).SequenceEqual([fury]), "one gain of the generator's Fury");
        check.Equal(fury, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Generators_Give_Fury_Once_Per_Cast_Whatever_The_Enemy_Count()
    {
        var f = StepFights.Tariq(enemies: 5);

        f.Cast<WildSwing>();
        f.Cast<FaceBreaker>();
        f.Cast<HeavyStrike>();

        Assert.Equal([3.0, 7.0, 12.0], f.Gains("Fury").Select(gain => gain.Value));
    }

    [Fact]
    public void Chain_Lightning_Gives_1_2_Fury_Per_Hit()
    {
        var f = StepFights.Tariq();

        f.Cast<ThunderCall>();

        f.Cast<ChainLightning>();

        using var check = new Checks(f);
        check.Equal(6, f.Gains("Fury").Count);
        foreach (var gain in f.Gains("Fury")) check.Equal(1.2, gain.Value, what: "a Chain Lightning hit's Fury");
        check.Equal(7.2, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Fury_Is_Capped_At_100()
    {
        var f = StepFights.Tariq();
        f.Set(Tariq.Fury, 98);

        f.Cast<WildSwing>();

        using var check = new Checks(f);
        check.Equal(100, f.Amount(Tariq.Fury));
        check.Equal(1.0, f.Overflows("Fury").Sum(overflow => overflow.Value));
    }

    [Fact]
    public void Skull_Crusher_Costs_25_Fury_And_Hammer_Storm_50()
    {
        var f = StepFights.Tariq();
        f.Set(Tariq.Fury, 100);

        f.Cast<SkullCrusher>();
        f.Cast<HammerStorm>();

        using var check = new Checks(f);
        check.True(f.Spends("Fury").Select(spend => spend.Value).SequenceEqual([25.0, 50.0]), "spends of 25 then 50");
        check.Equal(25, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Spenders_Need_Their_Fury()
    {
        var f = StepFights.Tariq();

        using var check = new Checks(f);
        f.Set(Tariq.Fury, 24);
        check.False(f.TryCast<SkullCrusher>().Succeeded);
        f.Set(Tariq.Fury, 49);
        check.False(f.TryCast<HammerStorm>().Succeeded);
        check.Equal(49, f.Amount(Tariq.Fury));

        f.Set(Tariq.Fury, 25);
        check.True(f.TryCast<SkullCrusher>().Succeeded);
        f.Set(Tariq.Fury, 50);
        check.True(f.TryCast<HammerStorm>().Succeeded);
    }

    [Fact]
    public void Culling_Strike_Spends_Up_To_10_Fury()
    {
        var f = StepFights.Tariq();
        f.SetHealth(0.2);

        f.Set(Tariq.Fury, 100);
        f.Cast<CullingStrike>();
        f.Wait(6);
        f.Set(Tariq.Fury, 6);
        f.Cast<CullingStrike>();
        f.Wait(6);
        f.Set(Tariq.Fury, 0);
        f.Cast<CullingStrike>();

        using var check = new Checks(f);
        check.True(f.Spends("Fury").Select(spend => spend.Value).SequenceEqual([10.0, 6.0]), "spends of 10 then 6, and none for the last");
        check.Equal(0, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Focused_Wrath_Makes_The_Next_Two_Spenders_52_Percent_Cheaper()
    {
        var f = StepFights.Tariq();
        f.Set(Tariq.Fury, 100);

        f.Cast<FocusedWrath>();

        f.Cast<SkullCrusher>();
        f.Cast<HammerStorm>();
        f.Cast<SkullCrusher>();

        Assert.Equal([12.0, 24.0, 25.0], f.Spends("Fury").Select(spend => spend.Value));
    }

    [Fact]
    public void Focused_Wrath_Lets_You_Cast_With_The_Reduced_Cost_Alone()
    {
        var f = StepFights.Tariq();

        f.Cast<FocusedWrath>();
        f.Set(Tariq.Fury, 12);

        f.Cast<SkullCrusher>();

        Assert.Equal([12.0], f.Spends("Fury").Select(spend => spend.Value));
    }

    [Fact]
    public void Focused_Wrath_Lasts_15_Seconds()
    {
        var f = StepFights.Tariq();

        f.Cast<FocusedWrath>();
        double end = f.CompletedAt("Focused Wrath") + 15;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Stacks(FocusedWrath.Buff) > 0);
        f.WaitUntil(end + 0.1);
        Assert.Equal(0, f.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void Each_Spender_Cast_Rolls_One_Spirit_Refund_At_Spirit_Over_1_Plus_Spirit()
    {
        var f = StepFights.Tariq(spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.Set(Tariq.Fury, 100);

        using var check = new Checks(f);
        f.Cast<SkullCrusher>();
        check.Equal(1, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "rolls after Skull Crusher");
        f.Cast<HammerStorm>();
        var rolls = procs.ChancesOf(Hero.SpiritRefundProc);
        check.Equal(2, rolls.Count, what: "rolls after Hammer Storm");
        foreach (double chance in rolls) check.Equal(0.2 / 1.2, chance, what: "a Spirit Refund roll's chance");
    }

    [Fact]
    public void Spirit_Refund_Is_Not_Rolled_For_Builders_Or_A_Culling_Strike_With_No_Fury()
    {
        var f = StepFights.Tariq(spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.SetHealth(0.2);

        using var check = new Checks(f);
        f.Cast<WildSwing>();
        f.Cast<FaceBreaker>();
        f.Cast<HeavyStrike>();
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls after the builders");

        f.Set(Tariq.Fury, 0);
        f.Cast<CullingStrike>();
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls after Culling Strike");
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Back_The_Discounted_Fury()
    {
        var f = StepFights.Tariq(spirit: 0.2);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.Set(Tariq.Fury, 100);

        f.Cast<FocusedWrath>();

        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.True(f.Spends("Fury").Select(spend => spend.Value).SequenceEqual([12.0]), "one spend of 12");
        check.Equal(100, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void A_Spirit_Refund_Gives_Back_The_Fury_A_Culling_Strike_Spent()
    {
        var f = StepFights.Tariq(spirit: 0.2);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.SetHealth(0.2);
        f.Set(Tariq.Fury, 10);

        f.Cast<CullingStrike>();
        f.Wait(1);

        using var check = new Checks(f);
        check.True(f.Spends("Fury").Select(spend => spend.Value).SequenceEqual([10.0]), "one spend of 10");
        check.Equal(10, f.Amount(Tariq.Fury));
    }
}
