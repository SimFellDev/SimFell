using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class XavianOverrideTests
{
    private const string EveryAbility = """
        actions=/attack
        actions+=/aura_of_solace,if=!buff.aura_of_solace.up
        actions+=/interrupt
        actions+=/taunt
        actions+=/decree_of_the_sun
        actions+=/omega_reprieval
        actions+=/solar_shield
        actions+=/shining_halo
        actions+=/solar_blades
        actions+=/sky_crash
        actions+=/ruptured_dawn
        actions+=/omnistrike
        actions+=/brilliant_flash
        actions+=/sun_strike,if=buff.suns_verdict.up
        actions+=/blinding_slash
        actions+=/brilliant_flare,if=cooldown.blinding_slash.remains>3
        actions+=/sun_strike
        """;

    private static readonly int[] EveryTalent = [.. Xavian.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Xavian", PrimaryStat = 200, Stamina = 500, Armor = 1000, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => FightOf(1, talents, lines);

    private static StepDriver FightOf(int enemies, int[] talents, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(XavianValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        return new StepDriver(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfXavian(string value, double amount) => new(OverrideKind.Hero, "xavian", value, amount);

    private static Xavian XavianOf(StepDriver fight) => (Xavian)fight.Hero;

    private static double Stat(StepDriver fight, StatType type) => fight.Context.MemberStat(fight.Context.HeroMember, type);

    private static double Taken(StepDriver fight, double amount) =>
        fight.Context.DealDamageTo(fight.Context.HeroMember, new IncomingHit(fight.Enemy, 1, "Bolt", amount, DamageSchool.Magic, TestFlags.NoRoll)).Amount;

    private static double SecondsOf(StepDriver fight, AuraDef aura, Actor? on = null) => (on ?? fight.Hero).Auras.Get(aura, fight.Now)!.Duration.TotalSeconds;

    private static IEnumerable<TunedValue> XavianValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Xavian).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> XavianValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in XavianValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Xavians_1440_Mana_Is_The_Tuned_Start_And_Maximum()
    {
        static void Check(double start, double most, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            Assert.Equal(start, fight.Amount(Xavian.Mana));
            Assert.Equal(most, fight.Max(Xavian.Mana));
        }
        Check(1440, 1440);
        Check(720, 2880, OfXavian("mana", 720), OfXavian("max_mana", 2880));
        Check(1000, 1000, OfXavian("max_mana", 1000));
    }

    [Fact]
    public void Xavians_Mana_Of_7_2_A_Second_And_6_Times_As_Much_Under_Spirit_Of_Heroism_Changes()
    {
        static void Check(double perSecond, double heroism, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            Assert.Equal(perSecond, XavianOf(fight).ManaPerSecond(fight.Context) / (1.0 + fight.Spirit()), 9);
            fight.Apply(Xavian.SpiritOfHeroismBuff);
            Assert.Equal(heroism, XavianOf(fight).ManaPerSecond(fight.Context) / (1.0 + fight.Spirit()), 9);
        }
        Check(7.2, 43.2);
        Check(28.8, 57.6, OfXavian("max_mana", 2880), OfXavian("mana_regen_rate", 0.001), OfXavian("spirit_of_heroism_mana_regen", 2));
    }

    [Theory]
    [InlineData(null, 0.0, 51.84)]
    [InlineData("out_of_combat_mana_regen_rate", 0.0072, 103.68)]
    [InlineData("out_of_combat_mana_regen_tick_time", 0.2, 25.92)]
    public void Xavians_Mana_Of_51_84_A_Second_Out_Of_Combat_Changes(string? value, double amount, double perSecond)
    {
        var fight = FightOf(0, [], value != null ? [OfXavian(value, amount)] : []);
        Assert.Equal(perSecond, XavianOf(fight).ManaPerSecond(fight.Context) / (1.0 + fight.Spirit()), 9);
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(5, 5)]
    public void Swift_Reprievals_3_Stacks_Are_The_Tuned_Ones(int? most, int stacks)
    {
        var fight = Fight([], most is { } amount ? [OfXavian("max_resources", amount)] : []);
        for (var i = 0; i < 9; i++) XavianOf(fight).GrantSwiftReprieval(fight.Context);
        Assert.Equal(stacks, fight.Stacks(Xavian.SwiftReprieval));
    }

    [Fact]
    public void Blindeds_2_Stacks_Of_0_2_Parry_Change_The_Debuff_And_Xavians_Parry_Together()
    {
        static void Check(int stacks, double parry, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var plain = Stat(fight, StatType.ParryChance);
            fight.Apply(BlindingSlash.Blinded, stacks: 9, on: fight.Enemy);
            Taken(fight, 1000);
            Assert.Equal(stacks, fight.Stacks(BlindingSlash.Blinded, fight.Enemy));
            Assert.Equal(stacks, fight.Stacks(Xavian.BlindedParry));
            Assert.Equal(plain + parry, Stat(fight, StatType.ParryChance), 9);
        }
        Check(2, 0.4);
        Check(4, 0.2, Ability("blinding_slash", "blinded_max_stacks", 4), OfXavian("blinded_parry_chance", 0.05));
    }

    [Fact]
    public void Solaris_Deals_The_Tuned_Share_Of_The_Overhealing_After_The_Tuned_Delay()
    {
        static void Check(double seconds, double damage, params EngineOverride[] lines)
        {
            var fight = FightOf(20, [], lines);
            XavianOf(fight).Solaris.Strike(fight.Context, 10_000);
            fight.Wait(3.0);
            var hits = fight.Ticks(2553);
            Assert.Equal(20, hits.Count);
            Assert.All(hits, hit => Assert.Equal(damage, hit.Value, 6));
            Assert.Equal(seconds, hits[0].Time.TotalSeconds, 3);
        }
        Check(0.5, 250);
        Check(2.0, 1000, OfXavian("solaris_overheal_share", 0.1), OfXavian("solaris_delay_seconds", 2), OfXavian("solaris_target_threshold", 20));
    }

    [Fact]
    public void Shifting_Spectrum_Follows_The_Tuned_Health_And_Damage_Taken()
    {
        static void Check(double at70, double at50, double at30, params EngineOverride[] lines)
        {
            var fight = Fight([ShiftingSpectrum.TalentId], lines);
            var health = fight.Context.HeroMember.Health;
            health.Lose(health.Max * 0.3, fight.Context);
            Assert.Equal(at70, Stat(fight, StatType.IncomingDamageMultiplier), 9);
            health.Lose(health.Max * 0.2, fight.Context);
            Assert.Equal(at50, Stat(fight, StatType.IncomingDamageMultiplier), 9);
            health.Lose(health.Max * 0.2, fight.Context);
            Assert.Equal(at30, Stat(fight, StatType.IncomingDamageMultiplier), 9);
        }
        Check(1.0, 1.0, 0.8);
        Check(1.0, 0.5, 0.5, Talent("shifting_spectrum", "health_threshold", 0.6), Talent("shifting_spectrum", "incoming_damage_multiplier", 0.5));
    }

    private static double[] Burst(int enemies, params EngineOverride[] lines)
    {
        var fight = FightOf(enemies, [Invictus.TalentId], lines);
        fight.Cast<SolarShield>();
        fight.Wait(1.0);
        return [.. fight.Ticks(2721).Select(hit => hit.Value)];
    }

    [Fact]
    public void Invictus_Deals_Critical_Chance_Times_1_Of_The_Shield_And_Falls_Off_Past_1_Enemy()
    {
        const string Value = "secondary_stat_boosts_crit_chance_crit_chance_to_damage_on_commit";
        var one = Assert.Single(Burst(1));
        Assert.Equal(22.998 * 300 * 0.05, one, 6);
        Assert.Equal(3.0 * one, Assert.Single(Burst(1, Talent("invictus", Value, 3))), 6);
        Assert.Equal(2.0 * one, Assert.Single(Burst(1, Ability("solar_shield", "absorb_strength_coefficient", 45.996))), 6);
        Assert.Equal([0.5 * one, 0.5 * one, 0.5 * one, 0.5 * one], Burst(4), (left, right) => Math.Abs(left - right) < 1e-6);
        Assert.Equal([one, one, one, one], Burst(4, Talent("invictus", Value + "_target_count_threshold", 4)), (left, right) => Math.Abs(left - right) < 1e-6);
    }

    [Fact]
    public void Solar_Shields_8_Seconds_Change_Its_Aura_Its_Absorb_And_Invictus_Armor_Together()
    {
        static void Check(double seconds, double scaler, double armor, params EngineOverride[] lines)
        {
            var fight = Fight([Invictus.TalentId], lines);
            var plain = Stat(fight, StatType.Armor);
            fight.Ability<SolarShield>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(seconds, SecondsOf(fight, SolarShield.Buff));
            Assert.Equal(seconds, SecondsOf(fight, Invictus.Armor));
            var absorb = Assert.Single(fight.Context.HeroMember.Absorbs);
            Assert.Equal(seconds, (absorb.EndTime - fight.Now).TotalSeconds, 6);
            Assert.Equal(scaler, absorb.ConsumptionScaler);
            Assert.Equal(armor, Stat(fight, StatType.Armor) / plain, 9);
        }
        Check(8.0, 0.5, 1.0);
        Check(12.0, 0.8, 2.0, Ability("solar_shield", "buff_duration", 12), Ability("solar_shield", "incoming_damage_multiplier", 0.8),
            Talent("invictus", "secondary_stat_boosts_expertise_expertise_to_armor_multiplier_scaler", 2));
    }

    [Fact]
    public void Decree_Of_The_Suns_3_And_5_Seconds_Change_Its_Auras_And_Its_8_Heals_Together()
    {
        static void Check(double immunity, double mitigation, double reduction, double multiplier, int heals, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var healed = 0;
            fight.Hero.OnHealingDone += (_, ability, _, _) => { if (ability is DecreeOfTheSun) healed++; };
            fight.Ability<DecreeOfTheSun>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(immunity, SecondsOf(fight, DecreeOfTheSun.Immunity));
            Assert.Equal(mitigation, Stat(fight, StatType.DamageMitigationScale));
            fight.Wait(immunity + 0.5);
            Assert.Equal(reduction, SecondsOf(fight, DecreeOfTheSun.DamageReduction));
            Assert.Equal(multiplier, Stat(fight, StatType.IncomingDamageMultiplier), 9);
            fight.Wait(30.0);
            Assert.Equal(heals, healed);
        }
        Check(3.0, 0.0, 5.0, 0.5, 8);
        Check(5.0, 0.2, 10.0, 0.25, 6, Ability("decree_of_the_sun", "self_buff_immunity_duration", 5),
            Ability("decree_of_the_sun", "immunity_damage_multiplier", 0.2),
            Ability("decree_of_the_sun", "self_buff_damage_reduction_duration", 10), Ability("decree_of_the_sun", "damage_reduction_multiplier", 0.25),
            Ability("decree_of_the_sun", "heal_period_seconds", 2.5));
    }

    [Theory]
    [InlineData(null, 0.0, 9)]
    [InlineData("aoe_duration", 24.0, 17)]
    [InlineData("aoe_period", 3.0, 5)]
    public void Shining_Halo_Pulses_Each_1_5_Of_Its_12_Seconds(string? value, double amount, int pulses)
    {
        var fight = Fight([], value != null ? [Ability("shining_halo", value, amount)] : []);
        fight.Ability<ShiningHalo>().Execute(fight.Context, fight.Enemy);
        fight.Wait(40.0);
        Assert.Equal(pulses, fight.Damage<ShiningHalo>().Count);
        Assert.False(fight.Has(ShiningHalo.Buff));
    }

    [Theory]
    [InlineData(null, 13)]
    [InlineData(0, 9)]
    [InlineData(12, 17)]
    public void Zenith_Technique_Adds_6_Seconds_To_Shining_Halo(int? seconds, int pulses)
    {
        const string Value = "targeted_leap_aoe_replaces_pulse_aoe_duration_extension";
        var fight = Fight([ZenithTechnique.TalentId], seconds is { } amount ? [Talent("zenith_technique", Value, amount)] : []);
        fight.Ability<ShiningHalo>().Execute(fight.Context, fight.Enemy);
        fight.Ability<SkyCrash>().Execute(fight.Context, fight.Enemy);
        fight.Wait(40.0);
        Assert.Equal(pulses, fight.Damage<ShiningHalo>().Count);
    }

    [Fact]
    public void Sunburns_9_Seconds_1_5_Seconds_And_0_9_Damage_Taken_Change()
    {
        const string Value = "at_target_instant_aoe_talent_adds_dot_dot_";
        static void Check(int ticks, double share, double taken, params EngineOverride[] lines)
        {
            var fight = Fight([SolarBurn.TalentId], lines);
            var plain = Taken(fight, 1000);
            fight.Ability<SolarBlades>().Execute(fight.Context, fight.Enemy);
            fight.Wait(1.0);
            Assert.Equal(taken, Taken(fight, 1000) / plain, 9);
            fight.Wait(40.0);
            var burned = fight.Ticks(2660);
            Assert.Equal(ticks, burned.Count);
            Assert.Equal(share, burned.Sum(hit => hit.Value) / Assert.Single(fight.Damage<SolarBlades>()).Value, 6);
        }
        Check(6, 1.0, 0.9);
        Check(4, 2.0, 0.5, Talent("solar_burn", Value + "duration", 12), Talent("solar_burn", Value + "period", 3),
            Talent("solar_burn", Value + "damage_scaler", 2), Talent("solar_burn", Value + "outgoing_damage_multiplier", 0.5));
        Check(0, 0.0, 1.0, Talent("solar_burn", Value + "duration", 0));
    }

    [Fact]
    public void Suns_Touchs_12_Seconds_And_0_3_Of_The_Hit_Change_Its_Damage()
    {
        static void Check(int ticks, double share, params EngineOverride[] lines)
        {
            var fight = Fight([SunsTouch.TalentId], lines);
            fight.Apply(Xavian.SwiftReprieval);
            fight.Cast<BrilliantFlash>();
            fight.Wait(40.0);
            var burned = fight.Ticks(2725);
            Assert.Equal(ticks, burned.Count);
            Assert.Equal(share, burned.Sum(hit => hit.Value) / Assert.Single(fight.Damage<BrilliantFlash>()).Value, 6);
        }
        Check(8, 0.3);
        Check(4, 0.6, Talent("suns_touch", "dot_hot_duration", 6), Talent("suns_touch", "dot_hot_direct_value_to_periodic_value_scaler", 0.6));
    }

    [Theory]
    [InlineData(null, 2)]
    [InlineData(5, 5)]
    [InlineData(0, 0)]
    public void Omega_Reprieval_Gives_2_Stacks(int? stacks, int held)
    {
        var fight = Fight([], stacks is { } amount ? [Ability("omega_reprieval", "stacks", amount)] : []);
        fight.Ability<OmegaReprieval>().Execute(fight.Context, fight.Enemy);
        Assert.Equal(held, fight.Stacks(OmegaReprieval.Buff));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(3, 3)]
    [InlineData(0, 0)]
    public void Golden_Hours_Omnistrike_Gives_1_Omega_Reprieval(int? stacks, int held)
    {
        var fight = Fight([GoldenHour.TalentId], stacks is { } amount ? [Talent("golden_hour", "omega_stacks", amount)] : []);
        fight.ForceProcs(_ => false);
        fight.Apply(GoldenHour.Buff);
        fight.Ability<Omnistrike>().Execute(fight.Context, fight.Enemy);
        Assert.Equal(held, fight.Stacks(OmegaReprieval.Buff));
        Assert.False(fight.Has(GoldenHour.Buff));
    }

    [Fact]
    public void Sunstrucks_30_Seconds_10_Stacks_And_100_And_50_Mana_Change()
    {
        static void Check(double seconds, int stacks, double mana, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Apply(SunStrike.Sunstruck, stacks: 50, on: fight.Enemy);
            Assert.Equal(seconds, SecondsOf(fight, SunStrike.Sunstruck, fight.Enemy));
            Assert.Equal(stacks, fight.Stacks(SunStrike.Sunstruck, fight.Enemy));
            fight.Set(Xavian.Mana, 0);
            fight.Ability<Omnistrike>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(mana, fight.Amount(Xavian.Mana), 9);
        }
        Check(30.0, 10, 550);
        Check(60.0, 4, 80, Ability("sun_strike", "sunstruck_seconds", 60), Ability("sun_strike", "sunstruck_max_stacks", 4),
            Ability("omnistrike", "sunstruck_mana_base", 50), Ability("omnistrike", "sunstruck_mana_per_additional_stack", 10));
    }

    [Fact]
    public void Brilliant_Flash_Under_Omega_Reprieval_Gives_0_12_Of_The_Tuned_Maximum_Mana()
    {
        static void Check(double mana, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Set(Xavian.Mana, 0);
            fight.Apply(OmegaReprieval.Buff);
            fight.Ability<BrilliantFlash>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(mana, fight.Gains("Mana")[0].Value, 9);
        }
        Check(172.8);
        Check(576, Ability("brilliant_flash", "enhanced_mana_share", 0.2), OfXavian("max_mana", 2880));
    }

    [Fact]
    public void Vanguard_Of_Vengeances_Stacks_Seconds_And_Parry_Change_Its_Auras()
    {
        static void Check(double parry, int stacks, double seconds, double spirit, params EngineOverride[] lines)
        {
            var fight = Fight([VanguardOfVengeance.TalentId], lines);
            Assert.Equal(parry, Stat(fight, StatType.ParryChance), 9);
            var plain = fight.Spirit();
            fight.Apply(VanguardOfVengeance.Buff, stacks: 99);
            Assert.Equal(stacks, fight.Stacks(VanguardOfVengeance.Buff));
            Assert.Equal(seconds, SecondsOf(fight, VanguardOfVengeance.Buff));
            Assert.Equal(spirit, fight.Spirit() - plain, 9);
        }
        Check(0.15, 20, 20.0, 0.1);
        Check(0.35, 5, 40.0, 0.05, Talent("vanguard_of_vengeance", "increased_parry_chance_increase", 0.3),
            Talent("vanguard_of_vengeance", "buff_stack_cap", 5), Talent("vanguard_of_vengeance", "buff_duration", 40),
            Talent("vanguard_of_vengeance", "buff_additional_spirit_per_stack", 0.01));
    }

    [Theory]
    [InlineData(null, 0.06)]
    [InlineData(0.5, 0.5)]
    public void Golden_Hours_Chance_Of_0_06_Changes_Its_Roll(double? chance, double rolled)
    {
        var fight = Fight([GoldenHour.TalentId], chance is { } amount ? [Talent("golden_hour", "proc_chance", amount)] : []);
        var procs = fight.ForceProcs(_ => null);
        fight.Ability<BlindingSlash>().Execute(fight.Context, fight.Enemy);
        Assert.Equal(rolled, Assert.Single(procs.ChancesOf(GoldenHour.ProcKey)), 12);
    }

    [Fact]
    public void Xavians_Dragon_Of_0_1_Maximum_Health_Has_No_Tuned_Value()
    {
        Assert.Equal(0.1, Fight([]).Hero.PerkRow!.DragonMaxHealthShare);
        Assert.DoesNotContain(XavianValues, value => value.Slug.Contains("dragon"));
    }

    private static MonteCarloResult Sim(Hero hero, int enemies) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100 });

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void The_Sweeps_Fight_Casts_Every_Ability_Of_Xavian(int enemies)
    {
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.None);
        var cast = new HashSet<string>();
        var dealt = new HashSet<int>();
        hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.Name);
        hero.OnDamageDealt += (in hit) => dealt.Add(hit.AbilityId);
        Sim(hero, enemies);
        Assert.Empty(hero.Abilities.OfType<XavianAbility>().Select(ability => ability.Name).Except(cast));
        Assert.Contains(1002721, dealt);
        Assert.Contains(1002660, dealt);
        Assert.Contains(1002725, dealt);
        Assert.Contains(1002553, dealt);
    }

    [Theory]
    [MemberData(nameof(XavianValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(XavianValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.Of([line]));
        Assert.NotSame(Tunings.Default, hero.Tunings);
        foreach (var enemies in new[] { 1, 9 })
        {
            var result = Sim(hero, enemies);
            Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
            Assert.True(double.IsFinite(result.MeanDtps!.Value) && result.MeanDtps > 0);
        }
    }
}
