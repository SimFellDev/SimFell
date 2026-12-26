using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class TariqOverrideTests
{
    private const string EveryAbility = """
        actions=/thunder_call
        actions+=/raging_tempest,if=!buff.thunder_call.up
        actions+=/leap_smash
        actions+=/focused_wrath
        actions+=/culling_strike
        actions+=/hammer_storm,if=buff.focused_wrath.up
        actions+=/skull_crusher,if=!buff.focused_wrath.up
        actions+=/heavy_strike
        actions+=/chain_lightning
        actions+=/face_breaker
        actions+=/wild_swing
        """;

    private const int ManyEnemies = 16;

    private static readonly FightOptions FullSpirit = new(HealthFollowsTime: true, StartingSpirit: 100);

    private static readonly int[] EveryTalent = [.. Tariq.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Tariq", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => FightOf(1, talents, lines);

    private static StepDriver FightOf(int enemies, int[] talents, params EngineOverride[] lines)
    {
        Assert.All(lines.Where(line => line.Kind != OverrideKind.Ability || AbilityFields.Find(line.Value) == null),
            line => Assert.Contains(TariqValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        var fight = new StepDriver(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        return fight;
    }

    private static EngineOverride[] Lines(params EngineOverride?[] lines) => [.. lines.OfType<EngineOverride>()];

    private static EngineOverride? Ability(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Ability, record, value, number) : null;

    private static EngineOverride? Talent(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Talent, record, value, number) : null;

    private static EngineOverride? OfHero(string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Hero, "tariq", value, number) : null;

    private static IEnumerable<TunedValue> TariqValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Tariq).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> TariqValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in TariqValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static MonteCarloResult Sim(int[] talents, int enemies, params EngineOverride[] lines)
    {
        var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility))
            .Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1, fight: FullSpirit);
    }

    private static void AssertAura(StepDriver fight, AuraDef aura, double seconds, int maxStacks)
    {
        var applied = fight.Hero.Auras.Apply(aura, fight.Now);
        Assert.Equal(seconds, applied.Duration.TotalSeconds);
        Assert.Equal(maxStacks, applied.MaxStacks);
    }

    private static double Hit<T>(StepDriver fight) where T : Ability
    {
        fight.Cast<T>(crit: false);
        fight.Wait(1.0);
        return fight.Damage<T>()[0].Value;
    }

    [Theory]
    [InlineData(null, null, 6, 7.2)]
    [InlineData(2.0, null, 6, 12.0)]
    [InlineData(null, 4.0, 4, 4.8)]
    public void Chain_Lightnings_1_2_Fury_A_Hit_And_6_Hits_Are_The_Overridden_Ones(double? fury, double? targets, int hits, double gained)
    {
        var fight = Fight([], Lines(Ability("chain_lightning", "fury_per_hit", fury), Ability("chain_lightning", "max_num_of_targets", targets)));
        fight.Apply(ThunderCall.Buff);
        fight.Set(Tariq.Fury, 0);
        fight.Cast<ChainLightning>();
        fight.Wait(1.0);
        Assert.Equal(hits, fight.Damage<ChainLightning>().Count);
        Assert.Equal(gained, fight.Amount(Tariq.Fury), 9);
    }

    [Theory]
    [InlineData(null, null, null, 0.3, 5.0)]
    [InlineData(0.6, 20.0, 0.1, 0.6, 3.0)]
    public void Culling_Strikes_Health_And_Fury_Are_The_Overridden_Ones(double? health, double? most, double? each, double limit, double multiplier)
    {
        var lines = Lines(Ability("culling_strike", "execute_health_fraction", health), Ability("culling_strike", "max_fury_spent", most),
            Ability("culling_strike", "damage_per_fury", each));
        double Struck(double fury)
        {
            var fight = Fight([], lines);
            fight.SetHealth(limit + 0.05);
            Assert.False(fight.TryCast<CullingStrike>().Succeeded);
            fight.SetHealth(limit - 0.05);
            fight.Set(Tariq.Fury, fury);
            return Hit<CullingStrike>(fight);
        }
        Assert.Equal(multiplier, Struck(100) / Struck(0), 9);
    }

    [Theory]
    [InlineData(null, null, null, 25.0, 12.0, 1.1)]
    [InlineData(40.0, 0.2, 1.5, 40.0, 8.0, 1.5)]
    public void Skull_Crushers_Cost_And_Focused_Wraths_Share_And_Damage_Are_The_Overridden_Ones(double? cost, double? share, double? damage,
        double plain, double focused, double multiplier)
    {
        var lines = Lines(Ability("skull_crusher", "cost", cost), Ability("focused_wrath", "cost_reduction", share),
            Ability("focused_wrath", "damage_increase", damage));
        var without = Fight([], lines);
        var hit = Hit<SkullCrusher>(without);
        Assert.Equal(plain, 100 - without.Amount(Tariq.Fury), 9);
        var with = Fight([], lines);
        with.Apply(FocusedWrath.Buff);
        with.Set(Tariq.Fury, focused);
        Assert.Equal(multiplier, Hit<SkullCrusher>(with) / hit, 9);
        Assert.Equal(0.0, with.Amount(Tariq.Fury), 9);
        Assert.False(with.Has(FocusedWrath.Buff));
    }

    [Theory]
    [InlineData(null, null, null, 2, 15.0, 3)]
    [InlineData(4.0, 30.0, 5.0, 4, 30.0, 5)]
    [InlineData(0.0, null, null, 0, 15.0, 3)]
    public void Focused_Wraths_Stacks_Duration_And_Limit_Are_The_Overridden_Ones(double? gained, double? seconds, double? limit, int stacks,
        double duration, int most)
    {
        var fight = Fight([], Lines(Ability("focused_wrath", "num_of_stacks", gained), Ability("focused_wrath", "duration", seconds),
            Ability("focused_wrath", "max_stacks_limit", limit)));
        fight.Cast<FocusedWrath>();
        Assert.Equal(stacks, fight.Stacks(FocusedWrath.Buff));
        AssertAura(fight, FocusedWrath.Buff, duration, most);
    }

    [Theory]
    [InlineData(null, null, new[] { 1.0, 1.35, 1.8225 })]
    [InlineData(4.0, 2.0, new[] { 1.0, 2.0, 4.0, 8.0 })]
    public void Hammer_Storms_Spins_And_Their_Ramp_Are_The_Overridden_Ones(double? spins, double? ramp, double[] multipliers)
    {
        var fight = Fight([], Lines(Ability("hammer_storm", "max_spins", spins), Ability("hammer_storm", "spin_ramp", ramp)));
        fight.Cast<HammerStorm>(crit: false);
        fight.Wait(2.0);
        var hits = fight.Damage<HammerStorm>();
        Assert.Equal(multipliers, hits.Select(hit => Math.Round(hit.Value / hits[0].Value, 9)));
    }

    [Theory]
    [InlineData(null, null, 0.35)]
    [InlineData(23.2, null, 0.175)]
    [InlineData(null, 8.12, 0.7)]
    public void Skull_Crushers_Two_Coefficients_Change_One_Hit_Each(double? strength, double? lightning, double share)
    {
        var fight = Fight([], Lines(Ability("skull_crusher", "strength_coefficient", strength),
            Ability("skull_crusher", "lightning_strength_coefficient", lightning)));
        fight.Apply(ThunderCall.Buff);
        fight.Cast<SkullCrusher>(crit: false);
        var bolt = Assert.Single(fight.Damage(SkullCrusher.LightningName)).Value;
        Assert.Equal(share, bolt / Assert.Single(fight.Damage<SkullCrusher>()).Value, 9);
    }

    [Theory]
    [InlineData(null, null, null, null, 8.0, 12.0, 0.3, 1.98 / 5.66)]
    [InlineData(5.0, 20.0, 2.83, 11.32, 5.0, 20.0, 0.5, 2.0)]
    public void Heavy_Strikes_Cooldown_Fury_And_Coefficients_Are_The_Overridden_Ones(double? cooldown, double? fury, double? cleave,
        double? lightning, double seconds, double gained, double cleaved, double bolted)
    {
        var fight = FightOf(2, [], Lines(Ability("heavy_strike", "cooldown", cooldown), Ability("heavy_strike", "fury_gain", fury),
            Ability("heavy_strike", "cleave_coefficient", cleave), Ability("heavy_strike", "lightning_coefficient", lightning)));
        Assert.Equal(seconds, fight.Ability<HeavyStrike>().BaseCooldownSeconds);
        fight.Apply(ThunderCall.Buff);
        fight.Set(Tariq.Fury, 0);
        fight.Cast<HeavyStrike>(crit: false);
        Assert.Equal(gained, fight.Amount(Tariq.Fury), 9);
        var hit = Assert.Single(fight.Ticks(HeavyStrike.TargetEffectId)).Value;
        Assert.Equal(cleaved, Assert.Single(fight.Ticks(HeavyStrike.CleaveEffectId)).Value / hit, 9);
        Assert.Equal(bolted, fight.Ticks(HeavyStrike.LightningEffectId)[0].Value / hit, 9);
    }

    [Theory]
    [InlineData(null, null, 26, 0.27)]
    [InlineData(2.0, null, 13, 0.14)]
    [InlineData(null, 10.0, 13, 0.14)]
    public void Raging_Currents_Period_And_Raging_Tempests_Seconds_Change_The_Strikes(double? period, double? seconds, int strikes, double expertise)
    {
        var fight = Fight([], Lines(Ability("raging_currents", "period_seconds", period), Ability("raging_tempest", "buff_seconds", seconds),
            Ability("raging_tempest", "max_stacks", 40)));
        var plain = fight.Expertise();
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<RagingTempest>(crit: false);
        fight.WaitUntil(fight.CompletedAt("Raging Tempest") + (seconds ?? 20.0) + 0.005);
        Assert.Equal(strikes, fight.Ticks(RagingCurrents.DamageEffectId).Count);
        Assert.Equal(expertise, fight.Expertise() - plain, 9);
        fight.Wait(5.0);
        Assert.Equal(strikes, fight.Ticks(RagingCurrents.DamageEffectId).Count);
    }

    [Theory]
    [InlineData(null, 0.2)]
    [InlineData(0.5, 0.5)]
    public void Blood_And_Thunders_Chance_Of_0_5_In_Place_Of_0_2_Is_Its_Roll(double? chance, double rolled)
    {
        var fight = Fight([BloodAndThunder.TalentId], Lines(Talent("blood_and_thunder", "proc_chance", chance)));
        var procs = fight.ForceProcs(key => key == BloodAndThunder.ProcKey ? false : null);
        fight.Cast<HeavyStrike>();
        Assert.Equal(rolled, Assert.Single(procs.ChancesOf(BloodAndThunder.ProcKey)), 9);
    }

    [Theory]
    [InlineData(null, 0.157983098)]
    [InlineData(0.5, 0.302103025)]
    [InlineData(0.0, 0.0)]
    public void Schisms_Average_Chance_Of_0_35_Changes_The_Chance_Of_Each_Cast(double? chance, double step)
    {
        var fight = Fight([Schism.TalentId], Lines(Talent("schism", "proc_chance", chance)));
        var procs = fight.ForceProcs(key => key == Schism.HammerStormProcKey ? false : null);
        fight.Cast<SkullCrusher>();
        fight.Wait(2.0);
        fight.Cast<SkullCrusher>();
        Assert.Equal([step, 2 * step], procs.ChancesOf(Schism.HammerStormProcKey), (left, right) => Math.Abs(left - right) < 1e-8);
    }

    [Theory]
    [InlineData(null, null, null, 2.5, 2.5, 2)]
    [InlineData(3.0, 4.0, 5.0, 3.0, 4.0, 5)]
    public void Schisms_Damage_Of_Each_Spender_And_Its_Stacks_Are_The_Overridden_Ones(double? single, double? area, double? limit,
        double crushed, double stormed, int stacks)
    {
        const string Value = "talent_chance_increased_spender_damage_";
        var lines = Lines(Talent("schism", Value + "heavy_single_target_attack_damage_multiplier", single),
            Talent("schism", Value + "aoe_attack_damage_multiplier", area), Talent("schism", "max_stacks", limit));
        double Boost<T>(AuraDef buff) where T : Ability
        {
            var fight = Fight([Schism.TalentId], lines);
            fight.ForceProcs(_ => false);
            fight.Apply(buff, stacks: 9);
            Assert.Equal(stacks, fight.Stacks(buff));
            var hit = Hit<T>(fight);
            Assert.Equal(stacks - 1, fight.Stacks(buff));
            var plain = Fight([Schism.TalentId], lines);
            plain.ForceProcs(_ => false);
            return hit / Hit<T>(plain);
        }
        Assert.Equal(crushed, Boost<SkullCrusher>(Schism.SkullCrusherBuff), 9);
        Assert.Equal(stormed, Boost<HammerStorm>(Schism.HammerStormBuff), 9);
    }

    [Fact]
    public void Tariqs_100_Fury_Is_The_Overridden_Maximum_And_The_Base_Of_Its_Shares()
    {
        static void Check(double most, double second, double tick, params EngineOverride[] lines)
        {
            var fight = Fight([Bloodline.TalentId], lines);
            Assert.Equal(most, fight.Max(Tariq.Fury));
            fight.Set(Tariq.Fury, 0);
            fight.Wait(4.05);
            Assert.Equal(second, fight.Amount(Tariq.Fury), 9);
            var ride = Fight([RideTheLightning.TalentId], lines);
            ride.Set(Tariq.Fury, 0);
            ride.Cast<ThunderCall>();
            ride.Wait(0.2);
            Assert.Equal(tick, ride.Gains("Fury")[0].Value, 9);
        }
        Check(100, 4.0, 0.143);
        Check(200, 8.0, 0.286, Lines(OfHero("max_resources", 200)));
        Check(100, 4.0, 0.5, Lines(Talent("bloodline", "passive_resource_generation_period", 2),
            Talent("bloodline", "passive_resource_generation_fury_per_tick", 0.02), Talent("ride_the_lightning", "rage_increase_rage_per_tick", 0.005)));
    }

    [Fact]
    public void Balancing_Damage_Aura_Of_2_In_Place_Of_1_Doubles_A_Hit() =>
        Assert.Equal(2.0, Hit<WildSwing>(Fight([], Lines(OfHero("balancing_damage_aura", 2)))) / Hit<WildSwing>(Fight([])), 9);

    [Fact]
    public void Base_Health_Of_2811_In_Place_Of_1811_Adds_1000_Health() =>
        Assert.Equal(1000.0, Fight([], Lines(OfHero("base_health", 2811))).Health() - Fight([]).Health(), 6);

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(4.0, 4.0)]
    public void Spirit_Points_Per_Refund_Of_4_In_Place_Of_1_Are_The_Points_Of_A_Refund(double? points, double gained)
    {
        var fight = Fight([], Lines(OfHero("spirit_points_per_refund", points)));
        fight.Hero.GuaranteedSpiritRefunds.Add(_ => true);
        fight.Cast<SkullCrusher>();
        Assert.Equal(gained, fight.Gains(Hero.SpiritPoints.Name)[0].Value, 9);
    }

    [Theory]
    [InlineData(null, null, 21.0, 0.05)]
    [InlineData(10.0, 0.2, 10.0, 0.2)]
    public void Thunder_Calls_Seconds_Change_Its_Buff_And_Ride_The_Lightnings_Haste_And_Fury_Together(double? seconds, double? added,
        double duration, double haste)
    {
        var fight = Fight([RideTheLightning.TalentId], Lines(Ability("thunder_call", "duration", seconds),
            Talent("ride_the_lightning", "charged_buff_talent_added_haste", added)));
        fight.Set(Tariq.Fury, 0);
        fight.Cast<ThunderCall>();
        var end = fight.CompletedAt("Thunder Call") + duration;
        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(ThunderCall.Buff));
        Assert.Equal(haste, fight.Haste(), 9);
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(ThunderCall.Buff));
        Assert.Equal(0.0, fight.Haste(), 9);
        var fury = fight.Amount(Tariq.Fury);
        fight.Wait(3.0);
        Assert.Equal(fury, fight.Amount(Tariq.Fury));
    }

    [Fact]
    public void Raging_Tempests_Seconds_Are_The_Seconds_Of_Ride_The_Lightnings_Haste()
    {
        var fight = Fight([RideTheLightning.TalentId], Lines(Ability("raging_tempest", "buff_seconds", 10)));
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<RagingTempest>();
        Assert.Equal(10.0, fight.Hero.Auras.Get(RideTheLightning.HasteBuff, fight.Now)!.Duration.TotalSeconds);
    }

    [Theory]
    [InlineData(null, null, null, 2, 2.6, 2.5)]
    [InlineData(4.0, 3.0, 5.0, 4, 4.0, 5.0)]
    [InlineData(0.0, null, null, 0, 1.0, 1.0)]
    public void Kill_Em_Alls_Stacks_Recovery_And_Damage_Are_The_Overridden_Ones(double? limit, double? recovery, double? damage, int stacks,
        double rate, double multiplier)
    {
        var fight = Fight([KillEmAll.TalentId], Lines(Talent("kill_em_all", "always_hit_window_buff_buff_max_stacks", limit),
            Talent("kill_em_all", "cooldown_acceleration", recovery),
            Talent("kill_em_all", "auto_attack_buff_talent_always_hit_window_buff_buff_auto_attack_buff_damage_scaler", damage)));
        var proc = true;
        fight.ForceProcs(key => key == KillEmAll.ProcKey ? proc : null);
        fight.Cast<WildSwing>();
        proc = false;
        Assert.Equal(stacks, fight.Stacks(KillEmAll.Buff));
        Assert.Equal(rate, fight.AccelerationRate<HeavyStrike>(), 9);
        fight.Cast<HeavyStrike>(crit: false);
        var plain = Fight([]);
        plain.Cast<HeavyStrike>(crit: false);
        Assert.Equal(multiplier, fight.Ticks(HeavyStrike.TargetEffectId)[0].Value / plain.Ticks(HeavyStrike.TargetEffectId)[0].Value, 9);
    }

    [Theory]
    [InlineData(null, null, 42.0, 0.08)]
    [InlineData(4.0, 0.3, 33.0, 0.3)]
    public void Square_Hammers_Seconds_A_Stack_And_Expertise_Are_The_Overridden_Ones(double? each, double? added, double ready, double expertise)
    {
        var fight = Fight([SquareHammer.TalentId], Lines(Talent("square_hammer", "cooldown_per_stack_seconds", each),
            Talent("square_hammer", "added_expertise_per_stack", added)));
        fight.Cast<ThunderCall>();
        fight.Apply(SquareHammer.Stacks, stacks: 3);
        var plain = fight.Expertise();
        fight.Cast<SkullCrusher>();
        Assert.Equal(expertise, fight.Expertise() - plain, 9);
        Assert.Equal(ready, fight.Seconds() + fight.Hero.GetCooldownRemains(fight.Ability<ThunderCall>(), fight.Now), 0.01);
    }

    [Fact]
    public void The_Durations_And_Stacks_Of_The_Talents_Auras_Are_The_Overridden_Ones()
    {
        const string Driven = "talent_auto_attack_buff_durational_stat_bonus_";
        int[] talents = [SquareHammer.TalentId, FarBeyondDriven.TalentId, KillEmAll.TalentId];
        var compiled = Fight(talents);
        AssertAura(compiled, SquareHammer.Stacks, 20.0, 5);
        AssertAura(compiled, SquareHammer.Active, 4.0, 1);
        AssertAura(compiled, FarBeyondDriven.Buff, 20.0, 5);
        AssertAura(compiled, KillEmAll.Buff, 8.0, 2);
        Assert.Equal(0.015, compiled.Spirit(), 9);
        var changed = Fight(talents, Lines(Talent("square_hammer", "stack_seconds", 30),
            Talent("square_hammer", "stacking_buff_consumed_by_next_spender_stacker_max_stacks", 8), Talent("square_hammer", "duration", 9),
            Talent("far_beyond_driven", Driven + "duration", 25), Talent("far_beyond_driven", Driven + "max_stacks", 7),
            Talent("far_beyond_driven", Driven + "stat_increase", 0.1), Talent("kill_em_all", "always_hit_window_buff_buff_duration", 12)));
        AssertAura(changed, SquareHammer.Stacks, 30.0, 8);
        AssertAura(changed, SquareHammer.Active, 9.0, 1);
        AssertAura(changed, FarBeyondDriven.Buff, 25.0, 7);
        AssertAura(changed, KillEmAll.Buff, 12.0, 2);
        Assert.Equal(0.1, changed.Spirit(), 9);
        Assert.True(changed.Hero.Auras.Get(KillEmAll.Buff, changed.Now)!.Def.IsProc);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(ManyEnemies, true)]
    public void The_Sweeps_Fight_Casts_Every_Ability(int enemies, bool everyTalent)
    {
        var cast = Sim(everyTalent ? EveryTalent : [], enemies).Casts.Select(at => at.Name).ToHashSet();
        var abilities = HeroImporter.Import(Build([])).Abilities.OfType<TariqAbility>().Select(ability => ability.Name).ToList();
        Assert.Equal(11, abilities.Count);
        Assert.Empty(abilities.Except(cast));
    }

    [Theory]
    [MemberData(nameof(TariqValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(TariqValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        foreach (var result in new[] { Sim([], 1, line), Sim(EveryTalent, ManyEnemies, line) })
        {
            Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
        }
    }
}
