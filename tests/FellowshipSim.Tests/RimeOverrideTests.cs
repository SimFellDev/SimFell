using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class RimeOverrideTests
{
    private static string EveryAbility(string firstSpenders, string lastSpenders) => $"""
        actions=/frost_ward
        actions+=/frigid_winds
        actions+=/wrath_of_winter
        actions+=/flight_of_the_navir
        actions+=/ice_blitz
        actions+=/winters_blessing
        actions+=/bursting_ice
        actions+=/cold_snap
        {firstSpenders}
        {lastSpenders}
        actions+=/freezing_torrent
        actions+=/frost_bolt
        """;

    private const string Blasts = "actions+=/talon_strike\nactions+=/glacial_blast";

    private const string Comets = "actions+=/rising_talons\nactions+=/ice_comet";

    private static readonly int[] EveryTalent = [.. Rime.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Rime", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) =>
        new(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)));

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static IEnumerable<TunedValue> RimeValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Rime).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> RimeValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in RimeValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Frost_Bolts_Resource_Gain_Of_4_In_Place_Of_3_Gives_4_Anima_A_Cast()
    {
        static double AnimaOfACast(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<FrostBolt>();
            return fight.Amount(Rime.Anima);
        }
        Assert.Equal(3.0, AnimaOfACast());
        Assert.Equal(4.0, AnimaOfACast(Ability("frost_bolt", "resource_gain", 4)));
    }

    [Fact]
    public void Frost_Wards_4_Seconds_Are_6_5_At_An_Override_Of_6_5()
    {
        static double Seconds(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<FrostWard>();
            return fight.Hero.Auras.Get(FrostWard.Buff, fight.Now)!.Duration.TotalSeconds;
        }
        Assert.Equal(4.0, Seconds());
        Assert.Equal(6.5, Seconds(Ability("frost_ward", "duration", 6.5)));
    }

    [Theory]
    [InlineData(null, 0.0, false)]
    [InlineData(1.5, 0.5, false)]
    [InlineData(1.0, 1.0, true)]
    [InlineData(0.8, 1.2, true)]
    public void Ice_Comets_Cost_Of_2_Winter_Orbs_Is_The_Overridden_One(double? cost, double left, bool hasNext)
    {
        var fight = Fight([], cost is { } amount ? [Ability("ice_comet", "cost", amount)] : []);
        fight.RimeOf().WinterOrbs = 2;
        fight.Cast<IceComet>();
        Assert.Equal(left, fight.Amount(Rime.WinterOrbsResource), 9);
        Assert.Equal(hasNext, fight.RimeOf().HasWinterOrbs(cost ?? 2.0));
    }

    [Fact]
    public void Six_Frost_Bolts_Make_2_Winter_Orbs_At_9_Anima_An_Orb_And_3_At_6()
    {
        static int OrbsOfSixCasts(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            for (var i = 0; i < 6; i++) fight.Cast<FrostBolt>();
            return fight.RimeOf().WinterOrbs;
        }
        Assert.Equal(2, OrbsOfSixCasts());
        Assert.Equal(3, OrbsOfSixCasts(new EngineOverride(OverrideKind.Hero, "rime", "anima_per_winter_orb", 6)));
    }

    [Fact]
    public void Max_Winter_Orbs_Of_7_In_Place_Of_5_Raises_The_Heros_Maximum()
    {
        Assert.Equal(5.0, Fight([]).Max(Rime.WinterOrbsResource));
        var fight = Fight([], new EngineOverride(OverrideKind.Hero, "rime", "max_winter_orbs", 7));
        for (var i = 0; i < 8; i++) fight.RimeOf().GenerateWinterOrbs(1, fight.Context, fight.Enemy);
        Assert.Equal(7, fight.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Harrowing_Ices_Duration_Of_12_And_31_Stacks_Change_Its_Aura_And_The_Stacks_It_Ends_At()
    {
        const string Value = "casted_debuff_aoe_damage_talent_stacking_damage_bonus_";
        var compiled = Fight([HarrowingIce.TalentId]);
        var applied = compiled.Hero.Auras.Apply(HarrowingIce.Buff, compiled.Now);
        Assert.Equal(12.0, applied.Duration.TotalSeconds);
        Assert.Equal(31, applied.MaxStacks);

        var changed = Fight([HarrowingIce.TalentId], Talent("harrowing_ice", Value + "duration", 20), Talent("harrowing_ice", Value + "max_stacks", 4));
        changed.Cast<FlightOfTheNavir>();
        applied = changed.Hero.Auras.Apply(HarrowingIce.Buff, changed.Now, stacks: 3);
        Assert.Equal(20.0, applied.Duration.TotalSeconds);
        Assert.Equal(4, applied.MaxStacks);
        var cooldown = changed.Hero.GetCooldownRemains(changed.Ability<FlightOfTheNavir>(), changed.Now);
        changed.Ability<BurstingIce>().DealPulse(changed.Context, changed.Enemy);
        Assert.False(changed.Has(HarrowingIce.Buff));
        Assert.Equal(cooldown - 5.0, changed.Hero.GetCooldownRemains(changed.Ability<FlightOfTheNavir>(), changed.Now), 3);
    }

    [Theory]
    [InlineData(null, 3.0, 6)]
    [InlineData(5.0, 5.0, 10)]
    public void Bursting_Ices_Duration_Changes_Its_Debuff_And_Its_Pulses_Together(double? seconds, double duration, int pulses)
    {
        var fight = Fight([], seconds is { } amount ? [Ability("bursting_ice", "aoe_duration", amount)] : []);
        fight.Cast<BurstingIce>();
        var start = fight.CompletedAt("Bursting Ice");
        fight.WaitUntil(start + duration - 0.1);
        Assert.True(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        Assert.True(fight.Has(BurstingIce.WintersEmbrace));
        fight.WaitUntil(start + duration + 0.1);
        Assert.False(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        Assert.False(fight.Has(BurstingIce.WintersEmbrace));
        fight.Wait(5.0);
        Assert.Equal(pulses, fight.Damage<BurstingIce>().Count);
    }

    [Fact]
    public void Winters_Embrace_At_Twice_The_Damage_In_Place_Of_1_2_Leaves_Bursting_Ice_As_It_Is()
    {
        static double Pulse(params EngineOverride[] lines)
        {
            var fight = Fight([], lines).WithoutDamageSpread();
            fight.Apply(BurstingIce.WintersEmbrace);
            fight.Ability<BurstingIce>().DealPulse(fight.Context, fight.Enemy);
            return Assert.Single(fight.Damage<BurstingIce>()).Value;
        }
        Assert.Equal(Pulse(), Pulse(Ability("bursting_ice", "buff_while_active_damage_scale_other_abilities", 2.0)), 6);
    }

    [Theory]
    [InlineData(null, 0.18, 0.09)]
    [InlineData(0.36, 0.36, 0.09)]
    public void Avalanches_Chance_To_Strike_Twice_Changes_Both_Chances_It_Rolls(double? chance, double twice, double trice)
    {
        var fight = Fight([Avalanche.TalentId], chance is { } amount ? [Talent("avalanche", "multi_strike_chance_to_strike_twice", amount)] : []);
        var procs = fight.ForceProcs(key => key == Avalanche.ProcKey ? true : null);
        fight.RimeOf().WinterOrbs = 2;
        fight.Cast<IceComet>();
        fight.Wait(4.0);
        Assert.Equal(twice + trice, Assert.Single(procs.ChancesOf(Avalanche.ProcKey)), 12);
        Assert.Equal(trice / (twice + trice), Assert.Single(procs.ChancesOf(Avalanche.SecondProcKey)), 12);
    }

    [Theory]
    [MemberData(nameof(RimeValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(RimeValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        foreach (var talents in new[] { EveryTalent, EveryTalent.Except([IcyTalons.TalentId]).ToArray() })
        {
            var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of([line]));
            Assert.NotSame(Tunings.Default, hero.Tunings);
            foreach (var actions in new[] { EveryAbility(Blasts, Comets), EveryAbility(Comets, Blasts) })
            {
                var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(actions))
                    .Run(SimTime.FromSeconds(30), 1, 3, degreeOfParallelism: 1);
                Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
            }
        }
    }

    [Fact]
    public void A_Duration_Of_0_In_Place_Of_12_Ends_Harrowing_Ice_At_Once_And_Glacial_Assault_With_No_Duration_Has_No_End()
    {
        const string Duration = "casted_debuff_aoe_damage_talent_stacking_damage_bonus_duration";
        var none = Fight([HarrowingIce.TalentId, GlacialAssault.TalentId], Talent("harrowing_ice", Duration, 0),
            Talent("glacial_assault", "instant_and_bonus_damage_max_stacks", 3));
        Assert.Equal(SimTime.Zero, none.Hero.Tunings.Aura(HarrowingIce.Buff).Duration);
        none.Wait(1.0);
        none.Hero.Auras.Apply(HarrowingIce.Buff, none.Now);
        Assert.False(none.Has(HarrowingIce.Buff));

        Assert.Equal(SimTime.Infinite, GlacialAssault.Buff.Duration);
        Assert.Equal(SimTime.Infinite, none.Hero.Tunings.Aura(GlacialAssault.Buff).Duration);
        none.Hero.Auras.Apply(GlacialAssault.Buff, none.Now);
        none.Wait(60.0);
        Assert.True(none.Has(GlacialAssault.Buff));
    }

    [Fact]
    public void Ice_Blitz_Of_0_Seconds_Raises_No_Damage()
    {
        static double Hit(params EngineOverride[] lines)
        {
            var fight = Fight([], lines).WithoutDamageSpread();
            fight.Cast<IceBlitz>();
            fight.Cast<FrostBolt>();
            fight.Wait(3.0);
            return Assert.Single(fight.Damage<FrostBolt>()).Value;
        }
        Assert.Equal(1.2, Hit() / Hit(Ability("ice_blitz", "buff_duration", 0)), 9);
    }
}
