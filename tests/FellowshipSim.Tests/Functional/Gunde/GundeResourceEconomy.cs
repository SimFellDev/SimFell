using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Talents;

namespace FellowshipSim.Tests.Functional;

public class GundeResourceEconomy
{
    private static readonly ProcKey FeatherProc = ProcKey.Of("blood_feather");

    [Fact(Skip = "Per the user: low importance")]
    public void A_Fight_Starts_With_No_Owed_In_Blood()
    {
        var fight = StepFights.Gunde();

        Assert.Equal(0, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Gunde_Has_No_Resource_Of_His_Own()
    {
        var fight = StepFights.Gunde();

        Assert.Equal(0, fight.Amount(Hero.SpiritPoints));
        foreach (var resource in fight.Hero.ResourceDefs) Assert.Empty(fight.Spends(resource.Name));
    }

    [Fact]
    public void A_Rend_Tick_Can_Spawn_A_Blood_Feather()
    {
        var fight = StepFights.Gunde();
        fight.Remove(OwedInBlood.Buff);
        fight.ForceProcs(key => key == FeatherProc ? true : null);

        fight.Cast<ReaversEdge>();

        fight.WaitUntil(2.5);
        Assert.Equal(0, fight.Stacks(OwedInBlood.Buff));
        fight.WaitUntil(3.6);
        Assert.Equal(1, fight.Stacks(OwedInBlood.Buff));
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
        var feathers = 0.0;
        var ticks = 0.0;
        for (var seed = 1; seed <= 300; seed++)
        {
            var fight = StepFights.Gunde(enemies: enemies, seed: seed);
            var procs = fight.ForceProcs(_ => null);
            fight.Cast<ReaversEdge>();
            procs.Rolls.Clear();
            fight.Remove(OwedInBlood.Buff);
            fight.WaitUntil(28.5);
            ticks += fight.Damage("Rend").Count;
            feathers += fight.Stacks(OwedInBlood.Buff);
        }

        Assert.Equal(9 * enemies * 300, ticks);
        Assert.InRange(feathers / ticks, chance * 0.92, chance * 1.08);
    }

    [Fact]
    public void A_Rend_Ticks_Rolls_Are_Pseudo_Random()
    {
        var fight = StepFights.Gunde(enemies: 2);
        var procs = fight.ForceProcs(key => key == FeatherProc ? false : null);

        fight.Cast<ReaversEdge>();
        fight.Wait(3.1);

        var chances = procs.ChancesOf(FeatherProc);
        using var check = new Checks(fight);
        check.Equal(2, chances.Count);
        check.Equal(1 - 0.64523506, chances[0], 1e-9);
        check.Equal(1 - 0.64523506 * 0.64523506, chances[1], 1e-9);
    }

    [Fact]
    public void Deep_Rend_Has_A_10_Percent_Chance_Of_3_Blood_Feathers_A_Tick_On_One_Enemy()
    {
        StepDriver Fight(int enemies, Func<int, bool> success)
        {
            var fight = StepFights.Gunde(enemies: enemies, talents: [DeepRend.TalentId]);
            fight.Remove(OwedInBlood.Buff);
            var rolls = 0;
            fight.ForceProcs(key => key == FeatherProc ? success(rolls++) : null);
            fight.Cast<ReaversEdge>();
            fight.Wait(3.5);
            return fight;
        }

        using var check = new Checks();
        check.Equal(3, Fight(1, _ => true).Stacks(OwedInBlood.Buff), what: "one enemy, the first roll a success");
        check.Equal(1, Fight(1, roll => roll > 0).Stacks(OwedInBlood.Buff), what: "one enemy, the first roll a failure");
        check.Equal(2, Fight(2, _ => true).Stacks(OwedInBlood.Buff), what: "two enemies");
    }

    [Fact]
    public void Deep_Rends_Roll_Comes_Before_The_Ticks_Own()
    {
        var fight = StepFights.Gunde(talents: [DeepRend.TalentId]);
        var procs = fight.ForceProcs(key => key == FeatherProc ? false : null);

        fight.Cast<ReaversEdge>();
        fight.Wait(3);

        Assert.Equal([1 - 0.98435807, 1.0], procs.ChancesOf(FeatherProc));
    }

    [Fact]
    public void Blood_Feathers_Stop_At_20_Alive()
    {
        var fight = StepFights.Gunde();
        fight.Remove(OwedInBlood.Buff);
        var gunde = (FellowshipSim.Core.Heroes.Gunde.Gunde)fight.Hero;

        for (var i = 0; i < 19; i++) gunde.CollectFeathers(fight.Context, 1);
        gunde.CollectFeathers(fight.Context, 3);
        gunde.CollectFeathers(fight.Context, 1);
        fight.Wait(0.9);
        gunde.CollectFeathers(fight.Context, 1);
        fight.Wait(0.2);
        gunde.CollectFeathers(fight.Context, 1);
        fight.Wait(1);

        Assert.Equal(23, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_Enemys_Death_Has_A_25_Percent_Chance_Of_A_Blood_Feather_With_Or_Without_Rend(bool rend)
    {
        var fight = StepFights.Gunde(enemies: 2);
        fight.Remove(OwedInBlood.Buff);
        var procs = fight.ForceProcs(key => key == FeatherProc ? true : null);

        if (rend) fight.Cast<ReaversEdge>();
        procs.Rolls.Clear();

        fight.Defeat(fight.Enemy);
        fight.Wait(1);

        using var check = new Checks(fight);
        check.True(procs.ChancesOf(FeatherProc).Any(chance => Math.Abs(chance - (1 - 0.90424562)) < 1e-9), "the first roll of 25%");
        check.Equal(1, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Feathers_Stop_Adding_Stacks_At_150()
    {
        var fight = StepFights.Gunde(spirit: 0.2);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Apply(OwedInBlood.Buff, stacks: 150);

        fight.Cast<ReaversEdge>();
        fight.Wait(1);

        Assert.Equal(150, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Owed_In_Blood_Needs_A_Stack()
    {
        var fight = StepFights.Gunde();
        fight.Remove(OwedInBlood.Buff);
        fight.Wait(0.01);

        using var check = new Checks(fight);
        check.False(fight.TryCast<OwedInBlood>().Succeeded);
        fight.Apply(OwedInBlood.Buff, stacks: 1);
        check.True(fight.TryCast<OwedInBlood>().Succeeded);
    }

    [Fact]
    public void Owed_In_Blood_Stacks_Last_90_Seconds_Up_To_150()
    {
        var fight = StepFights.Gunde();
        for (var i = 0; i < 200; i++) fight.Hero.Auras.Apply(OwedInBlood.Buff, fight.Now);

        var end = fight.Seconds() + 90;

        using var check = new Checks(fight);
        check.Equal(150, fight.Stacks(OwedInBlood.Buff));
        fight.WaitUntil(end - 0.1);
        check.Equal(150, fight.Stacks(OwedInBlood.Buff));
        fight.WaitUntil(end + 0.1);
        check.Equal(0, fight.Stacks(OwedInBlood.Buff));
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
        var fight = StepFights.Gunde();
        fight.Remove(OwedInBlood.Buff);
        fight.Apply(OwedInBlood.Buff, stacks: stacks);

        fight.Hero.TriggerDied(fight.Context);

        Assert.Equal(left, fight.Stacks(OwedInBlood.Buff));
    }

    [Theory]
    [InlineData(130)]
    [InlineData(1)]
    public void Gundes_Death_Removes_No_Owed_In_Blood_With_Bloodcraze(int stacks)
    {
        var fight = StepFights.Gunde(talents: [Bloodcraze.TalentId]);
        fight.Remove(OwedInBlood.Buff);
        fight.Apply(OwedInBlood.Buff, stacks: stacks);

        fight.Hero.TriggerDied(fight.Context);

        Assert.Equal(stacks, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void An_Enemys_Death_Removes_No_Owed_In_Blood()
    {
        var fight = StepFights.Gunde(enemies: 2);
        fight.Remove(OwedInBlood.Buff);
        fight.Apply(OwedInBlood.Buff, stacks: 10);

        fight.Defeat(fight.Enemies()[1]);
        fight.Wait(1);

        Assert.Equal(10, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Gundes_Death_Keeps_The_Rend_Owed_In_Blood_Saved()
    {
        double Rend(bool dies)
        {
            var fight = StepFights.Gunde();
            fight.Remove(OwedInBlood.Buff);
            fight.Apply(OwedInBlood.Buff, stacks: 10);
            if (dies) fight.Hero.TriggerDied(fight.Context);
            fight.Cast<OwedInBlood>();
            return ((FellowshipSim.Core.Heroes.Gunde.Gunde)fight.Hero).Rend.RawTotal(fight.Enemy);
        }

        Assert.Equal(Rend(dies: false), Rend(dies: true), 6);
    }

    [Fact]
    public void A_Spirit_Refund_Creates_5_Blood_Feathers_And_A_Spirit_Point()
    {
        var fight = StepFights.Gunde(spirit: 0.2);
        fight.Remove(OwedInBlood.Buff);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.Cast<ReaversEdge>();
        fight.Wait(1);

        using var check = new Checks(fight);
        check.Equal(5, fight.Stacks(OwedInBlood.Buff));
        check.Equal(1, fight.Amount(Hero.SpiritPoints), 0.01);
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
        var fight = StepFights.Gunde(enemies: 3, spirit: 0.2);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.FillResources();

        fight.Cast(ability);
        fight.Wait(5);

        Assert.Single(procs.ChancesOf(Hero.SpiritRefundProc));
    }

    [Fact]
    public void Abilities_That_Apply_No_Rend_Do_Not_Roll_A_Spirit_Refund()
    {
        var fight = StepFights.Gunde(spirit: 0.2);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.Apply(OwedInBlood.Buff, stacks: 10);
        fight.Cast<OwedInBlood>();

        fight.Cast<Attack>();
        fight.Cast<Warbound>();
        fight.Cast<Slaughter>();

        using var check = new Checks(fight);
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(0, fight.Amount(Hero.SpiritPoints), 0.01);
    }
}
