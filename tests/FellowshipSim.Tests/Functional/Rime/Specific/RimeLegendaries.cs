using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class RimeLegendaries
{
    [Theory]
    [InlineData(false, 3.0)]
    [InlineData(true, 5.0)]
    public void Skandis_Decree_Makes_Bursting_Ice_Last_5_Seconds(bool legendary, double duration)
    {
        var fight = StepFights.Rime(legendaries: legendary ? [SkandisDecree.LegsItemId] : null);

        fight.Cast<BurstingIce>();
        var end = fight.CompletedAt("Bursting Ice") + duration;

        using var check = new Checks(fight);
        fight.WaitUntil(end - 0.1);
        check.True(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        check.True(fight.Has(BurstingIce.WintersEmbrace));
        fight.WaitUntil(end + 0.1);
        check.False(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        check.False(fight.Has(BurstingIce.WintersEmbrace));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void Skandis_Decree_Bursting_Ice_Pulses_Every_Hasted_Half_Second_For_5_Seconds(double haste)
    {
        var tick = 0.5 / (1 + haste);
        var pulses = FullTicks(5.0, tick) + PartialTick(5.0, tick, 0.1);
        var fight = StepFights.Rime(haste: haste, legendaries: [SkandisDecree.LegsItemId]);

        fight.Cast<BurstingIce>();
        fight.Wait(6.0);

        Assert.Equal(pulses, fight.Damage<BurstingIce>().Count);
    }

    [Fact]
    public void Each_Freezing_Torrent_Tick_Gives_A_Frostwyrms_Spite_Stack_For_15_Seconds()
    {
        var fight = StepFights.Rime(legendaries: [FrostwyrmsSpite.HeadItemId]);

        fight.Cast<FreezingTorrent>();
        fight.Wait(1.0);

        var ticks = fight.Damage<FreezingTorrent>();
        var end = ticks.Last().Time.TotalSeconds + 15.0;

        using var check = new Checks(fight);
        check.Equal(ticks.Count, fight.Stacks(FrostwyrmsSpite.Buff));
        fight.WaitUntil(end - 0.1);
        check.Equal(ticks.Count, fight.Stacks(FrostwyrmsSpite.Buff));
        fight.WaitUntil(end + 0.1);
        check.Equal(0, fight.Stacks(FrostwyrmsSpite.Buff));
    }

    [Fact]
    public void Frostwyrms_Spite_Stacks_Up_To_30()
    {
        var fight = StepFights.Rime(legendaries: [FrostwyrmsSpite.HeadItemId]);
        fight.Apply(FrostwyrmsSpite.Buff, stacks: 28);

        fight.Cast<FreezingTorrent>();

        Assert.Equal(30, fight.Stacks(FrostwyrmsSpite.Buff));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(30)]
    public void Cold_Snap_Consumes_Every_Stack_For_30_Percent_More_Damage_Each(int stacks)
    {
        double ColdSnapHit(int stacks, out int stacksLeft)
        {
            var fight = StepFights.Rime(legendaries: [FrostwyrmsSpite.HeadItemId]).WithoutDamageSpread();
            if (stacks > 0) fight.Apply(FrostwyrmsSpite.Buff, stacks: stacks);

            fight.Cast<ColdSnap>();

            stacksLeft = fight.Stacks(FrostwyrmsSpite.Buff);
            return fight.Damage<ColdSnap>().Single().Value;
        }

        var plainHit = ColdSnapHit(0, out _);
        var spiteHit = ColdSnapHit(stacks, out var stacksLeft);

        using var check = new Checks();
        check.Ratio(1 + 0.3 * stacks, spiteHit / plainHit);
        check.Equal(0, stacksLeft);
    }

    [Theory]
    [InlineData(2, 5, 2)]
    [InlineData(4, 5, 4)]
    [InlineData(5, 3, 2)]
    public void Cold_Snap_Hits_One_More_Enemy_Per_Stack_Consumed(int stacks, int enemies, int extraHits)
    {
        var fight = StepFights.Rime(enemies: enemies, legendaries: [FrostwyrmsSpite.HeadItemId]);
        fight.Apply(FrostwyrmsSpite.Buff, stacks: stacks);

        fight.Cast<ColdSnap>();

        var spiteHits = fight.Damage(FrostwyrmsSpite.DamageName);

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage<ColdSnap>().Count);
        check.Equal(extraHits, spiteHits.Count);
        check.True(spiteHits.All(hit => hit.Target != fight.Enemy.Name), "no extra hit on the target");
        check.Equal(extraHits, spiteHits.Select(hit => hit.Target).Distinct().Count(), what: "enemies hit once each");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(8)]
    public void Each_Extra_Hit_Deals_Cold_Snaps_Damage_Reduced_Beyond_3_Enemies(int extraEnemies)
    {
        var fight = StepFights.Rime(enemies: extraEnemies + 1, legendaries: [FrostwyrmsSpite.HeadItemId]).WithoutDamageSpread();
        fight.Apply(FrostwyrmsSpite.Buff, stacks: extraEnemies);

        fight.Cast<ColdSnap>();

        var targetHit = fight.Damage<ColdSnap>().Single().Value;
        var spiteHits = fight.Damage(FrostwyrmsSpite.DamageName);
        var expected = extraEnemies > 3 ? Math.Sqrt(3.0 / extraEnemies) : 1.0;

        using var check = new Checks(fight);
        check.Equal(extraEnemies, spiteHits.Count);
        foreach (var hit in spiteHits) check.Ratio(expected, hit.Value / targetHit, what: $"extra hit on {hit.Target}");
    }

    [Fact]
    public void Cold_Snaps_Extra_Hits_Give_No_Winter_Orb()
    {
        var fight = StepFights.Rime(enemies: 4, legendaries: [FrostwyrmsSpite.HeadItemId]);
        fight.Apply(FrostwyrmsSpite.Buff, stacks: 3);

        fight.Cast<ColdSnap>();

        using var check = new Checks(fight);
        check.Equal(3, fight.Damage(FrostwyrmsSpite.DamageName).Count);
        check.Equal(1, fight.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Winters_Blessing_Gives_2_Stacks_Of_Undulating_Spirit()
    {
        var fight = StepFights.Rime(legendaries: [UndulatingSpirit.ChestItemId]);
        Assert.Equal(0, fight.Stacks(UndulatingSpirit.Buff));

        fight.Cast<WintersBlessing>();

        Assert.Equal(2, fight.Stacks(UndulatingSpirit.Buff));
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void A_Winter_Orb_Spender_Uses_A_Stack_And_Always_Triggers_A_Spirit_Refund(string spender)
    {
        var fight = StepFights.Rime(legendaries: [UndulatingSpirit.ChestItemId]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.RimeOf().WinterOrbs = 2;

        fight.Cast<WintersBlessing>();

        fight.Cast(spender);
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(1, fight.Stacks(UndulatingSpirit.Buff));
        check.Equal(2, fight.RimeOf().WinterOrbs);
        check.Equal(1, fight.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void A_Spender_Uses_A_Stack_Instead_Of_Rolling_For_A_Spirit_Refund()
    {
        var fight = StepFights.Rime(legendaries: [UndulatingSpirit.ChestItemId]);
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.RimeOf().WinterOrbs = 2;

        fight.Cast<WintersBlessing>();

        fight.Cast<GlacialBlast>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls");
        check.Equal(1, fight.Stacks(UndulatingSpirit.Buff));
        check.Equal(2, fight.RimeOf().WinterOrbs);
        check.Equal(1, fight.Stacks(Hero.RisingSpirit));
    }

    [Fact]
    public void Two_Stacks_Give_Two_Certain_Spirit_Refunds()
    {
        var fight = StepFights.Rime(legendaries: [UndulatingSpirit.ChestItemId]);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.RimeOf().WinterOrbs = 5;

        fight.Cast<WintersBlessing>();

        for (var i = 0; i < 3; i++) fight.Cast<GlacialBlast>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(UndulatingSpirit.Buff));
        check.Equal(3, fight.RimeOf().WinterOrbs);
        check.Equal(2, fight.Stacks(Hero.RisingSpirit));
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Cold Snap")]
    [InlineData("Bursting Ice")]
    public void An_Ability_That_Spends_No_Winter_Orbs_Uses_No_Stack(string ability)
    {
        var fight = StepFights.Rime(legendaries: [UndulatingSpirit.ChestItemId]);

        fight.Cast<WintersBlessing>();

        fight.Cast(ability);

        Assert.Equal(2, fight.Stacks(UndulatingSpirit.Buff));
    }
}
