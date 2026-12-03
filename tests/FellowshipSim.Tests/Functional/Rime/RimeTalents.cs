using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeTalents
{
    private static void ColdSnapWhenReady(StepDriver f)
    {
        while (f.Charges<ColdSnap>() == 0) f.Wait(0.5);
        f.Cast<ColdSnap>();
    }

    [Fact]
    public void Greater_Glacial_Blast_Adds_40_Percent_Damage_To_Glacial_Blast()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 2;

        plainScenario.Cast<GlacialBlast>();
        double plainBlastDamage = plainScenario.Damage<GlacialBlast>().First().Value;

        var greaterScenario = StepFights.Rime(talents: [GreaterGlacialBlast.TalentId]).WithoutDamageSpread();
        greaterScenario.RimeOf().WinterOrbs = 2;

        greaterScenario.Cast<GlacialBlast>();
        double greaterBlastDamage = greaterScenario.Damage<GlacialBlast>().First().Value;

        AssertRatio(1.4, greaterBlastDamage / plainBlastDamage);
    }

    [Fact]
    public void Greater_Glacial_Blast_Adds_40_Percent_Damage_To_Talon_Strike()
    {
        var plainScenario = StepFights.Rime(talents: [IcyTalons.TalentId]).WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 1;

        plainScenario.Cast<TalonStrike>();
        double plainStrikeDamage = plainScenario.Damage<TalonStrike>().First().Value;

        var greaterScenario = StepFights.Rime(talents: [IcyTalons.TalentId, GreaterGlacialBlast.TalentId]).WithoutDamageSpread();
        greaterScenario.RimeOf().WinterOrbs = 1;

        greaterScenario.Cast<TalonStrike>();
        double greaterStrikeDamage = greaterScenario.Damage<TalonStrike>().First().Value;

        AssertRatio(1.4, greaterStrikeDamage / plainStrikeDamage);
    }

    [Fact]
    public void Burstbolter_Adds_30_Percent_Damage_To_Bursting_Ice()
    {
        double FirstPulse(params int[] talents)
        {
            var f = StepFights.Rime(talents: talents).WithoutDamageSpread();

            f.Cast<BurstingIce>();
            f.Wait(4.0);
            return f.Damage<BurstingIce>().First().Value;
        }

        AssertRatio(1.3, FirstPulse(Burstbolter.TalentId) / FirstPulse());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Soulfrost_Torrent_Ticks_Are_Certain_Crits_Scaled_Again_By_Crit_Chance(double crit)
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FreezingTorrent>();
        double plainTickDamage = plainScenario.Damage<FreezingTorrent>().First().Value;

        var soulfrostScenario = StepFights.Rime(crit: crit, talents: [SoulfrostTorrent.TalentId]).WithoutDamageSpread();
        soulfrostScenario.Apply(SoulfrostTorrent.Buff);

        soulfrostScenario.Cast<FreezingTorrent>();
        var ticks = soulfrostScenario.Damage<FreezingTorrent>();

        using var check = new Checks(soulfrostScenario);
        check.True(ticks.Count > 0, "the torrent ticked");
        for (int i = 0; i < ticks.Count; i++)
            check.Ratio((2 + crit) * (1 + crit), ticks[i].Value / plainTickDamage, what: $"tick {i + 1}");
    }

    [Fact]
    public void Biting_Cold_Makes_Critical_Strikes_10_Percent_Stronger()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>(crit: true);
        double plainCritDamage = plainScenario.Damage<FrostBolt>().First().Value;

        var bitingColdScenario = StepFights.Rime(talents: [BitingCold.TalentId]).WithoutDamageSpread();

        bitingColdScenario.Cast<FrostBolt>(crit: true);
        double bitingCritDamage = bitingColdScenario.Damage<FrostBolt>().First().Value;

        AssertRatio(1.1, bitingCritDamage / plainCritDamage);
    }

    [Fact]
    public void Icy_Talons_Replaces_Glacial_Blast_And_Ice_Comet()
    {
        var f = StepFights.Rime(talents: [IcyTalons.TalentId]);
        f.RimeOf().WinterOrbs = 5;

        using var check = new Checks(f);
        check.False(f.TryCast<GlacialBlast>().Succeeded);
        check.False(f.TryCast<IceComet>().Succeeded);
        check.Equal(5, f.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Glacial_Assault_Gains_A_Stack_From_Each_Cold_Snap_Up_To_4()
    {
        var f = StepFights.Rime(talents: [GlacialAssault.TalentId]);

        using var check = new Checks(f);
        for (int stacks = 1; stacks <= 5; stacks++)
        {
            ColdSnapWhenReady(f);
            check.Equal(Math.Min(stacks, 4), f.Stacks(GlacialAssault.Buff), what: $"stacks after Cold Snap {stacks}");
        }
    }

    [Fact]
    public void Glacial_Assault_Free_Blast_Deals_40_Percent_More_And_Uses_Up_The_Stacks()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();
        plainScenario.RimeOf().WinterOrbs = 2;

        plainScenario.Cast<GlacialBlast>();
        double plainBlastDamage = plainScenario.Damage<GlacialBlast>().First().Value;

        var glacialAssaultScenario = StepFights.Rime(talents: [GlacialAssault.TalentId]).WithoutDamageSpread();
        glacialAssaultScenario.Apply(GlacialAssault.Buff, stacks: 4);
        glacialAssaultScenario.RimeOf().WinterOrbs = 0;

        glacialAssaultScenario.Cast<GlacialBlast>();
        double freeBlastDamage = glacialAssaultScenario.Damage<GlacialBlast>().First().Value;

        using var check = new Checks(glacialAssaultScenario);
        check.Ratio(1.4, freeBlastDamage / plainBlastDamage);
        check.Equal(0, glacialAssaultScenario.Stacks(GlacialAssault.Buff));
        check.False(glacialAssaultScenario.TryCast<GlacialBlast>().Succeeded);
    }

    [Fact]
    public void A_Free_Glacial_Assault_Talon_Strike_Strikes_5_Times()
    {
        var f = StepFights.Rime(talents: [GlacialAssault.TalentId, IcyTalons.TalentId]);
        f.Apply(GlacialAssault.Buff, stacks: 4);

        f.Cast<TalonStrike>();
        f.Wait(3.0);

        Assert.Equal(5, f.Damage<TalonStrike>().Count);
    }

    [Fact]
    public void Icy_Flow_Gains_A_Stack_From_Cold_Snap_For_15_Seconds()
    {
        var f = StepFights.Rime(talents: [IcyFlow.TalentId]);

        f.Cast<ColdSnap>();
        double start = f.CompletedAt("Cold Snap");

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(IcyFlow.Buff));

        f.WaitUntil(start + 14.9);
        check.Equal(1, f.Stacks(IcyFlow.Buff));
        f.WaitUntil(start + 15.1);
        check.Equal(0, f.Stacks(IcyFlow.Buff));
    }

    [Theory]
    [InlineData(false, 0.0)]
    [InlineData(false, 0.2)]
    [InlineData(false, 0.4)]
    [InlineData(true, 0.0)]
    [InlineData(true, 0.2)]
    [InlineData(true, 0.4)]
    public void Icy_Flow_Hastes_And_Crits_The_Next_Glacial_Blast(bool greater, double haste)
    {
        var f = StepFights.Rime(haste: haste, talents: greater ? [IcyFlow.TalentId, GreaterGlacialBlast.TalentId] : [IcyFlow.TalentId]);

        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();
        f.RimeOf().WinterOrbs = 2;

        using var check = new Checks(f);
        check.Equal(2, f.Stacks(IcyFlow.Buff));

        f.Cast<GlacialBlast>();

        check.Seconds((greater ? 2.0 : 1.5) / (1 + haste + 0.5), f.LastCastDuration("Glacial Blast"));
        check.Equal(0.2, f.Damage<GlacialBlast>().First().CritChance);
        check.Equal(1, f.Stacks(IcyFlow.Buff));
    }

    [Fact]
    public void Icy_Flow_Crits_The_Next_Ice_Comet()
    {
        var f = StepFights.Rime(talents: [IcyFlow.TalentId]);

        f.Cast<ColdSnap>();
        f.RimeOf().WinterOrbs = 2;

        f.Cast<IceComet>();
        f.Wait(4.0);

        using var check = new Checks(f);
        check.Equal(0.2, f.Damage<IceComet>().First().CritChance);
        check.Equal(0, f.Stacks(IcyFlow.Buff));
    }

    [Fact]
    public void Icy_Flow_Applies_To_Cold_Shower_Comets_And_Not_To_Avalanche_Extras()
    {
        var f = StepFights.Rime(talents: [IcyFlow.TalentId, ColdShower.TalentId, Avalanche.TalentId]);
        f.ForceProcs(key => key == ColdShower.ProcKey || key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? false : null);

        f.Cast<ColdSnap>();
        f.Cast<FreezingTorrent>();
        f.Wait(5.0);

        var comets = f.Damage<IceComet>();

        using var check = new Checks(f);
        check.Equal(0.2, comets[0].CritChance, what: "the first Cold Shower comet's crit chance");
        check.True(comets.Skip(1).All(comet => comet.CritChance == 0), "no other comet has crit chance");
    }

    [Fact]
    public void Frostweavers_Wrath_Gives_A_Stack_For_20_Seconds_When_An_Orb_Is_Gained()
    {
        var f = StepFights.Rime(talents: [FrostweaversWrath.TalentId]);
        f.ForceProcs(key => key == FrostweaversWrath.ProcKey ? true : null);

        f.Cast<ColdSnap>();
        double start = f.CompletedAt("Cold Snap");

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(FrostweaversWrath.Buff));

        f.WaitUntil(start + 19.9);
        check.Equal(1, f.Stacks(FrostweaversWrath.Buff));
        f.WaitUntil(start + 20.1);
        check.Equal(0, f.Stacks(FrostweaversWrath.Buff));
    }

    [Fact]
    public void Frostweavers_Wrath_Has_A_20_Percent_Chance_When_Orbs_Are_Gained()
    {
        var f = StepFights.Rime(talents: [FrostweaversWrath.TalentId]);
        var procs = f.ForceProcs(key => key == FrostweaversWrath.ProcKey ? false : null);

        f.Cast<ColdSnap>();

        Assert.Equal([0.2], procs.ChancesOf(FrostweaversWrath.ProcKey));
    }

    [Fact]
    public void Frostweavers_Wrath_Stacks_Up_To_2()
    {
        var f = StepFights.Rime(talents: [FrostweaversWrath.TalentId]);
        f.ForceProcs(key => key == FrostweaversWrath.ProcKey ? true : null);

        ColdSnapWhenReady(f);
        ColdSnapWhenReady(f);
        ColdSnapWhenReady(f);

        Assert.Equal(2, f.Stacks(FrostweaversWrath.Buff));
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void Frostweavers_Wrath_Makes_The_Next_Spender_A_Certain_Crit(string spender)
    {
        var f = StepFights.Rime(talents: [FrostweaversWrath.TalentId]);
        f.ForceProcs(key => key == FrostweaversWrath.ProcKey ? true : null);

        f.Cast<ColdSnap>();
        f.RimeOf().WinterOrbs = 2;

        f.Cast(spender);
        f.Wait(4.0);

        using var check = new Checks(f);
        check.Equal(1.0, f.Damage(spender).First().CritChance);
        check.Equal(0, f.Stacks(FrostweaversWrath.Buff));
    }

    [Theory]
    [InlineData("Talon Strike")]
    [InlineData("Rising Talons")]
    public void Frostweavers_Wrath_Crits_Only_The_First_Spike_Or_Wave(string spender)
    {
        var f = StepFights.Rime(talents: [IcyTalons.TalentId, FrostweaversWrath.TalentId]);
        f.ForceProcs(key => key == FrostweaversWrath.ProcKey ? true : null);

        f.Cast<ColdSnap>();
        f.RimeOf().WinterOrbs = 3;

        f.Cast(spender);
        f.Wait(5.0);

        var hits = f.Damage(spender);

        using var check = new Checks(f);
        check.Equal(3, hits.Count);
        check.Equal(1.0, hits[0].CritChance, what: "first hit's crit chance");
        check.Equal(0.0, hits[1].CritChance, what: "second hit's crit chance");
        check.Equal(0.0, hits[2].CritChance, what: "third hit's crit chance");
        check.Equal(0, f.Stacks(FrostweaversWrath.Buff));
    }

    [Fact]
    public void Frostweavers_Wrath_Crits_Only_The_First_Comet_Of_An_Avalanche()
    {
        var f = StepFights.Rime(talents: [Avalanche.TalentId, FrostweaversWrath.TalentId]);
        f.ForceProcs(key => key == FrostweaversWrath.ProcKey || key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? false : null);

        f.Cast<ColdSnap>();
        f.RimeOf().WinterOrbs = 2;

        f.Cast<IceComet>();
        f.Wait(4.0);

        var comets = f.Damage<IceComet>();

        using var check = new Checks(f);
        check.Equal(2, comets.Count);
        check.Equal(1.0, comets[0].CritChance, what: "first comet's crit chance");
        check.Equal(0.0, comets[1].CritChance, what: "extra comet's crit chance");
        check.Equal(0, f.Stacks(FrostweaversWrath.Buff));
    }

    [Fact]
    public void Navirs_Keeper_Makes_The_Next_2_Cold_Snaps_Free_Of_Charges()
    {
        var f = StepFights.Rime(talents: [NavirsKeeper.TalentId]);

        f.Cast<FlightOfTheNavir>();

        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();

        Assert.False(f.TryCast<ColdSnap>().Succeeded);
    }

    [Fact]
    public void Free_Cold_Snaps_From_Navirs_Keeper_Still_Give_Glacial_Assault_Stacks()
    {
        var f = StepFights.Rime(talents: [NavirsKeeper.TalentId, GlacialAssault.TalentId]);

        f.Cast<FlightOfTheNavir>();

        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();
        f.Cast<ColdSnap>();

        Assert.Equal(4, f.Stacks(GlacialAssault.Buff));
    }

    [Fact]
    public void Cold_Shower_Throws_A_Free_Ice_Comet_From_A_Torrent_Tick()
    {
        var f = StepFights.Rime(talents: [ColdShower.TalentId]);
        f.ForceProcs(key => key == ColdShower.ProcKey ? true : null);

        f.Cast<FreezingTorrent>();
        f.Wait(4.0);

        using var check = new Checks(f);
        check.Equal(f.Damage<FreezingTorrent>().Count, f.Damage<IceComet>().Count);
        check.Equal(0, f.Spends("Winter Orbs").Count);
    }

    [Fact]
    public void Cold_Shower_Has_A_7_Percent_Chance_Per_Torrent_Tick()
    {
        var f = StepFights.Rime(talents: [ColdShower.TalentId]);
        var procs = f.ForceProcs(key => key == ColdShower.ProcKey ? false : null);

        f.Cast<FreezingTorrent>();

        using var check = new Checks(f);
        check.Equal(f.Damage<FreezingTorrent>().Count, procs.ChancesOf(ColdShower.ProcKey).Count);
        check.True(procs.ChancesOf(ColdShower.ProcKey).All(chance => chance == 0.07));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 3)]
    public void Avalanche_Follows_An_Ice_Comet_With_1_Or_2_Extra_Comets(bool second, int comets)
    {
        var f = StepFights.Rime(talents: [Avalanche.TalentId]);
        f.ForceProcs(key => key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? second : null);
        f.RimeOf().WinterOrbs = 2;

        f.Cast<IceComet>();
        f.Wait(4.0);

        using var check = new Checks(f);
        check.Equal(comets, f.Damage<IceComet>().Count);
        check.Equal(0, f.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Avalanche_Has_An_18_Percent_Chance_Of_1_Extra_Comet_And_9_Percent_Of_2()
    {
        var f = StepFights.Rime(talents: [Avalanche.TalentId]);
        var procs = f.ForceProcs(key => key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? false : null);
        f.RimeOf().WinterOrbs = 2;

        f.Cast<IceComet>();
        f.Wait(4.0);

        double anyExtra = procs.ChancesOf(Avalanche.ProcKey).Single();
        double twoRatherThanOne = procs.ChancesOf(Avalanche.SecondProcKey).Single();

        using var check = new Checks(f);
        check.Equal(0.18, anyExtra * (1 - twoRatherThanOne), what: "the chance of 1 extra comet");
        check.Equal(0.09, anyExtra * twoRatherThanOne, what: "the chance of 2 extra comets");
    }

    [Fact]
    public void Avalanche_Extra_Comets_Do_Not_Trigger_Avalanche()
    {
        var f = StepFights.Rime(talents: [Avalanche.TalentId]);
        f.ForceProcs(key => key == Avalanche.ProcKey || key == Avalanche.SecondProcKey ? true : null);
        f.RimeOf().WinterOrbs = 2;

        f.Cast<IceComet>();
        f.Wait(4.0);

        Assert.Equal(3, f.Damage<IceComet>().Count);
    }

    [Fact]
    public void Avalanche_Is_Triggered_By_The_First_Wave_Of_Rising_Talons()
    {
        var f = StepFights.Rime(talents: [IcyTalons.TalentId, Avalanche.TalentId]);
        f.ForceProcs(key => key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? false : null);
        f.RimeOf().WinterOrbs = 1;

        f.Cast<RisingTalons>();
        f.Wait(5.0);

        Assert.Single(f.Damage<IceComet>());
    }

    [Fact]
    public void Avalanche_Is_Triggered_By_Cold_Shower_Comets()
    {
        var f = StepFights.Rime(talents: [ColdShower.TalentId, Avalanche.TalentId]);
        f.ForceProcs(key => key == ColdShower.ProcKey || key == Avalanche.ProcKey ? true : key == Avalanche.SecondProcKey ? false : null);

        f.Cast<FreezingTorrent>();
        f.Wait(5.0);

        Assert.Equal(2 * f.Damage<FreezingTorrent>().Count, f.Damage<IceComet>().Count);
    }

    [Fact]
    public void Coalescing_Frost_Erupts_3_Seconds_After_The_Last_Stack()
    {
        var f = StepFights.Rime(talents: [CoalescingFrost.TalentId]);

        f.Cast<FreezingTorrent>();
        f.Wait(6.0);

        AssertSeconds(f.Damage<FreezingTorrent>().Last().Time.TotalSeconds + 3.0, f.Damage("Coalescing Frost").Single().Time.TotalSeconds);
    }

    [Fact]
    public void Coalescing_Frost_Eruption_Grows_With_The_Number_Of_Hits()
    {
        double EruptionPerHit(double haste)
        {
            var f = StepFights.Rime(haste: haste, talents: [CoalescingFrost.TalentId]).WithoutDamageSpread();

            f.Cast<FreezingTorrent>();
            f.Wait(6.0);
            return f.Damage("Coalescing Frost").Single().Value / f.Damage<FreezingTorrent>().Count;
        }

        AssertRatio(1.0, EruptionPerHit(0.5) / EruptionPerHit(0.0));
    }

    [Fact]
    public void Coalescing_Frost_Has_A_50_Percent_Chance_Of_2_Stacks_On_A_Critical_Hit()
    {
        var f = StepFights.Rime(talents: [CoalescingFrost.TalentId], crit: 1.0);
        var procs = f.ForceProcs(key => key == CoalescingFrost.DoubleStackProc ? false : null);

        f.Cast<FreezingTorrent>();

        using var check = new Checks(f);
        check.Equal(f.Damage<FreezingTorrent>().Count, procs.ChancesOf(CoalescingFrost.DoubleStackProc).Count);
        check.True(procs.ChancesOf(CoalescingFrost.DoubleStackProc).All(chance => chance == 0.5));
    }

    [Fact]
    public void Coalescing_Frost_Critical_Torrent_Hits_Can_Give_2_Stacks()
    {
        double Eruption(bool doubled)
        {
            var f = StepFights.Rime(talents: [CoalescingFrost.TalentId], crit: 1.0).WithoutDamageSpread();
            f.ForceProcs(key => key == CoalescingFrost.DoubleStackProc ? doubled : null);

            f.Cast<FreezingTorrent>();
            f.Wait(6.0);
            return f.Damage("Coalescing Frost").Single().Value;
        }

        AssertRatio(2.0, Eruption(doubled: true) / Eruption(doubled: false));
    }

    [Fact]
    public void Harrowing_Ice_Pulses_Deal_3_Percent_More_For_Each_Earlier_Pulse()
    {
        var f = StepFights.Rime(talents: [HarrowingIce.TalentId]).WithoutDamageSpread();

        f.Cast<BurstingIce>();
        f.Wait(4.0);

        var pulses = f.Damage<BurstingIce>();

        using var check = new Checks(f);
        check.Equal(6, pulses.Count);
        for (int k = 1; k < pulses.Count; k++)
            check.Ratio(1 + 0.03 * k, pulses[k].Value / pulses[0].Value, $"pulse {k + 1}");
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Cascading_Blitz_Sends_A_Swallow_For_Each_Anima_During_Ice_Blitz(bool blitz, int swallows)
    {
        var f = StepFights.Rime(talents: [CascadingBlitz.TalentId]);

        if (blitz) f.Cast<IceBlitz>();

        f.Cast<FrostBolt>();
        f.Wait(2.0);

        Assert.Equal(swallows, f.Damage("Frost Swallows").Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Cascading_Blitz_And_Bursting_Swallows_Chain_Until_A_Swallow_Does_Not_Trigger(int triggers)
    {
        var f = StepFights.Rime(talents: [CascadingBlitz.TalentId, BurstingSwallows.TalentId]);
        int rolls = 0;
        f.ForceProcs(key => key == BurstingSwallows.ProcKey ? rolls++ < triggers : null);

        f.Cast<IceBlitz>();

        f.Cast<ColdSnap>();
        f.Wait(3.0);

        using var check = new Checks(f);
        check.Equal(triggers, f.Damage<BurstingIce>().Count);
        check.Equal(triggers, f.Gains("Anima").Count);
        check.Equal(3 + triggers, f.Damage("Frost Swallows").Count);
    }
}
