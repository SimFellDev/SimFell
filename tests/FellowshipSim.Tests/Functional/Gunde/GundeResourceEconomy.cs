using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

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

    [Theory]
    [InlineData(1, 1.0)]
    [InlineData(2, 0.5)]
    [InlineData(3, 0.33)]
    [InlineData(4, 0.25)]
    [InlineData(5, 0.2)]
    [InlineData(6, 0.1667)]
    [InlineData(7, 0.15)]
    [InlineData(12, 0.15)]
    public void A_Rend_Ticks_Chance_Of_A_Blood_Feather_Is_By_The_Enemies_With_Rend(int enemies, double chance)
    {
        double feathers = 0, ticks = 0;
        for (int seed = 1; seed <= 300; seed++)
        {
            var f = StepFights.Gunde(enemies: enemies, seed: seed);
            var procs = f.ForceProcs(_ => null);
            f.Cast<ReaversEdge>();
            procs.Rolls.Clear();
            f.Remove(OwedInBlood.Buff);
            f.WaitUntil(28.5);
            ticks += f.Damage("Rend").Count;
            feathers += f.Stacks(OwedInBlood.Buff);
        }

        Assert.Equal(9 * enemies * 300, ticks);
        Assert.InRange(feathers / ticks, chance * 0.92, chance * 1.08);
    }

    [Fact]
    public void A_Rend_Ticks_Rolls_Are_Pseudo_Random()
    {
        var f = StepFights.Gunde(enemies: 2);
        var procs = f.ForceProcs(key => key == FeatherProc ? false : null);

        f.Cast<ReaversEdge>();
        f.Wait(3.1);

        var chances = procs.ChancesOf(FeatherProc);
        using var check = new Checks(f);
        check.Equal(2, chances.Count);
        check.Equal(1 - 0.64523506, chances[0], 1e-9);
        check.Equal(1 - 0.64523506 * 0.64523506, chances[1], 1e-9);
    }

    [Fact]
    public void Deep_Rend_Has_A_10_Percent_Chance_Of_3_Blood_Feathers_A_Tick_On_One_Enemy()
    {
        StepDriver Fight(int enemies, Func<int, bool> success)
        {
            var f = StepFights.Gunde(enemies: enemies, talents: [DeepRend.TalentId]);
            f.Remove(OwedInBlood.Buff);
            int rolls = 0;
            f.ForceProcs(key => key == FeatherProc ? success(rolls++) : null);
            f.Cast<ReaversEdge>();
            f.Wait(3.5);
            return f;
        }

        using var check = new Checks();
        check.Equal(3, Fight(1, _ => true).Stacks(OwedInBlood.Buff), what: "one enemy, the first roll a success");
        check.Equal(1, Fight(1, roll => roll > 0).Stacks(OwedInBlood.Buff), what: "one enemy, the first roll a failure");
        check.Equal(2, Fight(2, _ => true).Stacks(OwedInBlood.Buff), what: "two enemies");
    }

    [Fact]
    public void Deep_Rends_Roll_Comes_Before_The_Ticks_Own()
    {
        var f = StepFights.Gunde(talents: [DeepRend.TalentId]);
        var procs = f.ForceProcs(key => key == FeatherProc ? false : null);

        f.Cast<ReaversEdge>();
        f.Wait(3);

        Assert.Equal([1 - 0.98435807, 1.0], procs.ChancesOf(FeatherProc));
    }

    [Fact]
    public void Blood_Feathers_Stop_At_20_Alive()
    {
        var f = StepFights.Gunde();
        f.Remove(OwedInBlood.Buff);
        var gunde = (FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero;

        for (int i = 0; i < 19; i++) gunde.CollectFeathers(f.Context, 1);
        gunde.CollectFeathers(f.Context, 3);
        gunde.CollectFeathers(f.Context, 1);
        f.Wait(0.9);
        gunde.CollectFeathers(f.Context, 1);
        f.Wait(0.2);
        gunde.CollectFeathers(f.Context, 1);
        f.Wait(1);

        Assert.Equal(23, f.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Enemys_Death_Has_A_25_Percent_Chance_Of_A_Blood_Feather_With_Or_Without_Rend(bool rend)
    {
        var f = StepFights.Gunde(enemies: 2);
        f.Remove(OwedInBlood.Buff);
        var procs = f.ForceProcs(key => key == FeatherProc ? true : null);

        if (rend) f.Cast<ReaversEdge>();
        procs.Rolls.Clear();

        f.Defeat(f.Enemy);
        f.Wait(1);

        using var check = new Checks(f);
        check.True(procs.ChancesOf(FeatherProc).Any(chance => Math.Abs(chance - (1 - 0.90424562)) < 1e-9), "the first roll of 25%");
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

    [Theory]
    [InlineData(130, 65)]
    [InlineData(83, 41)]
    [InlineData(25, 12)]
    [InlineData(9, 4)]
    [InlineData(5, 2)]
    [InlineData(1, 0)]
    public void Gundes_Death_Removes_Half_Of_Owed_In_Blood(int stacks, int left)
    {
        var f = StepFights.Gunde();
        f.Remove(OwedInBlood.Buff);
        f.Apply(OwedInBlood.Buff, stacks: stacks);

        f.Hero.TriggerDied(f.Context);

        Assert.Equal(left, f.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(130)]
    [InlineData(1)]
    public void Gundes_Death_Removes_No_Owed_In_Blood_With_Bloodcraze(int stacks)
    {
        var f = StepFights.Gunde(talents: [Bloodcraze.TalentId]);
        f.Remove(OwedInBlood.Buff);
        f.Apply(OwedInBlood.Buff, stacks: stacks);

        f.Hero.TriggerDied(f.Context);

        Assert.Equal(stacks, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void An_Enemys_Death_Removes_No_Owed_In_Blood()
    {
        var f = StepFights.Gunde(enemies: 2);
        f.Remove(OwedInBlood.Buff);
        f.Apply(OwedInBlood.Buff, stacks: 10);

        f.Defeat(f.Enemies()[1]);
        f.Wait(1);

        Assert.Equal(10, f.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Gundes_Death_Keeps_The_Rend_Owed_In_Blood_Saved()
    {
        double Rend(bool dies)
        {
            var f = StepFights.Gunde();
            f.Remove(OwedInBlood.Buff);
            f.Apply(OwedInBlood.Buff, stacks: 10);
            if (dies) f.Hero.TriggerDied(f.Context);
            f.Cast<OwedInBlood>();
            return ((FellowshipSim.Core.Heroes.Gunde.Gunde)f.Hero).Rend.RawTotal(f.Enemy);
        }

        Assert.Equal(Rend(dies: false), Rend(dies: true), 6);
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
