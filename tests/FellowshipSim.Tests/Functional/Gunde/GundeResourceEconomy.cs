using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GundeResourceEconomy
{
    private const string FeatherProc = "blood_feather";

    [Fact(Skip = "Per the user: low importance")]
    public void A_Fight_Starts_With_No_Owed_In_Blood()
    {
        var f = StepFights.Gunde();

        Assert.Equal(0, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Gunde_Has_No_Resource_Of_His_Own()
    {
        var f = StepFights.Gunde();

        Assert.Equal(0, f.Amount(Hero.SpiritPoints));
        foreach (var resource in f.Hero.ResourceDefs) Assert.Empty(f.Spends(resource.Name));
    }

    [Fact]
    public void A_Rend_Tick_Can_Spawn_A_Blood_Feather()
    {
        var f = StepFights.Gunde();
        f.Remove(OwedInBlood.Buff);
        f.ForceProcs(key => key == FeatherProc ? true : null);

        f.Cast<ReaversEdge>();

        f.WaitUntil(2.5);
        Assert.Equal(0, f.Stacks(OwedInBlood.Buff));
        f.WaitUntil(3.6);
        Assert.Equal(1, f.Stacks(OwedInBlood.Buff));
    }

    [Fact(Skip = "The chance of a Blood Feather per Rend tick is unknown (the engine's 15% is an estimate from one log)")]
    public void A_Rend_Tick_Has_A_Chance_Of_A_Blood_Feather()
    {
        var f = StepFights.Gunde();
        f.Remove(OwedInBlood.Buff);
        var procs = f.ForceProcs(_ => null);

        f.Cast<ReaversEdge>();
        f.Wait(3.1);

        Assert.Contains(procs.ChancesOf(FeatherProc), chance => Math.Abs(chance - 0.15) < 1e-9);
    }

    [Fact]
    public void An_Enemy_Dying_With_Rend_Has_A_25_Percent_Chance_Of_A_Blood_Feather()
    {
        var f = StepFights.Gunde(enemies: 2);
        f.Remove(OwedInBlood.Buff);
        var procs = f.ForceProcs(key => key == FeatherProc ? true : null);

        f.Cast<ReaversEdge>();
        procs.Rolls.Clear();

        f.Defeat(f.Enemy);
        f.Wait(1);

        using var check = new Checks(f);
        check.True(procs.ChancesOf(FeatherProc).Any(chance => Math.Abs(chance - 0.25) < 1e-9), "a roll at 25%");
        check.Equal(1, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Feathers_Stop_Adding_Stacks_At_150()
    {
        var f = StepFights.Gunde(spirit: 0.2);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.Apply(OwedInBlood.Buff, stacks: 150);

        f.Cast<ReaversEdge>();
        f.Wait(1);

        Assert.Equal(150, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Owed_In_Blood_Needs_A_Stack()
    {
        var f = StepFights.Gunde();
        f.Remove(OwedInBlood.Buff);
        f.Wait(0.01);

        using var check = new Checks(f);
        check.False(f.TryCast<OwedInBlood>().Succeeded);
        f.Apply(OwedInBlood.Buff, stacks: 1);
        check.True(f.TryCast<OwedInBlood>().Succeeded);
    }

    [Fact]
    public void Owed_In_Blood_Stacks_Last_90_Seconds_Up_To_150()
    {
        var f = StepFights.Gunde();
        for (int i = 0; i < 200; i++) f.Hero.Auras.Apply(OwedInBlood.Buff, f.Now);

        double end = f.Seconds() + 90;

        using var check = new Checks(f);
        check.Equal(150, f.Stacks(OwedInBlood.Buff));
        f.WaitUntil(end - 0.1);
        check.Equal(150, f.Stacks(OwedInBlood.Buff));
        f.WaitUntil(end + 0.1);
        check.Equal(0, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void A_Spirit_Refund_Creates_5_Blood_Feathers_And_A_Spirit_Point()
    {
        var f = StepFights.Gunde(spirit: 0.2);
        f.Remove(OwedInBlood.Buff);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        f.Cast<ReaversEdge>();
        f.Wait(1);

        using var check = new Checks(f);
        check.Equal(5, f.Stacks(OwedInBlood.Buff));
        check.Equal(1, f.Amount(Hero.SpiritPoints), 0.01);
    }

    [Theory]
    [InlineData("Double Strike")]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Grim Carve")]
    [InlineData("Heart Splitter")]
    [InlineData("Rupture")]
    [InlineData("Bloodbound Spirit")]
    public void Each_Cast_That_Applies_Rend_Rolls_One_Spirit_Refund(string ability)
    {
        var f = StepFights.Gunde(enemies: 3, spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.FillResources();

        f.Cast(ability);
        f.Wait(5);

        Assert.Single(procs.ChancesOf(Hero.SpiritRefundProc));
    }

    [Fact]
    public void Abilities_That_Apply_No_Rend_Do_Not_Roll_A_Spirit_Refund()
    {
        var f = StepFights.Gunde(spirit: 0.2);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        f.Apply(OwedInBlood.Buff, stacks: 10);
        f.Cast<OwedInBlood>();

        f.Cast<Attack>();
        f.Cast<Warbound>();
        f.Cast<Slaughter>();

        using var check = new Checks(f);
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(0, f.Amount(Hero.SpiritPoints), 0.01);
    }
}
