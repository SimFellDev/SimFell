using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class MeikoOverrideTests
{
    internal const string EveryAbility = """
        actions=/attack
        actions+=/stagger
        actions+=/taunt
        actions+=/gust
        actions+=/cyclone
        actions+=/twin_souls_army_of_one
        actions+=/twin_souls_bulwark
        actions+=/stone_shield
        actions+=/stone_stomp
        actions+=/serenity
        actions+=/double_palm_strike
        actions+=/spirited_vortex
        actions+=/earthfist_barrage
        actions+=/lashing_stormkick
        actions+=/rising_storm
        actions+=/rising_earth
        actions+=/shatter_earth,if=time>20
        actions+=/earth_fist,if=buff.kick_technique.up&buff.stormfall.up
        actions+=/spirit_palm,if=buff.kick_technique.up
        actions+=/wind_kick,if=buff.fist_technique.up&buff.earthfall.up
        actions+=/spirit_palm,if=buff.fist_technique.up
        actions+=/earth_fist,if=buff.palm_technique.up&!buff.spirited_vortex.up
        actions+=/wind_kick,if=buff.palm_technique.up
        actions+=/spirit_palm,if=!buff.spirited_vortex.up|!buff.spirited_strikes.up
        actions+=/wind_kick,if=!buff.stormfall.up|buff.stormfall.stack>=2
        actions+=/earth_fist
        """;

    private static readonly int[] EveryTalent = [.. Meiko.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Meiko", PrimaryStat = 200, Stamina = 500, Armor = 1000, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) =>
        new StepDriver(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines))).WithoutDamageSpread();

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfMeiko(string value, double amount) => new(OverrideKind.Hero, "meiko", value, amount);

    private static double Dodge(StepDriver fight) => fight.Context.MemberStat(fight.Context.HeroMember, StatType.DodgeChance);

    private static double Taken(StepDriver fight, double amount) =>
        fight.Context.DealDamageTo(fight.Context.HeroMember, new IncomingHit(fight.Enemy, 1, "Bolt", amount, DamageSchool.Magic, TestFlags.NoRoll)).Amount;

    private static IEnumerable<TunedValue> MeikoValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Meiko).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> MeikoValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in MeikoValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static double[] Barrage(params EngineOverride[] lines)
    {
        var fight = Fight([], lines);
        fight.Cast<EarthFist>();
        fight.Cast<WindKick>();
        fight.Cast<EarthfistBarrage>();
        fight.Wait(1.0);
        return [.. fight.Damage<EarthfistBarrage>().Select(hit => hit.Value)];
    }

    [Fact]
    public void Earthfist_Barrage_At_Twice_1_2696_Agility_Leaves_Its_Uppercut_With_Either_Line()
    {
        var compiled = Barrage();
        var field = Barrage(Ability("earthfist_barrage", "coefficient", 2.5392));
        var tuned = Barrage(Ability("earthfist_barrage", "agility_coefficient", 2.5392));
        Assert.Equal(5, compiled.Length);
        Assert.Equal(field, tuned);
        for (var i = 0; i < 4; i++) Assert.Equal(2.0, field[i] / compiled[i], 9);
        Assert.Equal(compiled[4], field[4], 6);
        var uppercut = Barrage(Ability("earthfist_barrage", "final_hit_agility_coefficient", 5.8766));
        Assert.Equal(compiled[0], uppercut[0]);
        Assert.Equal(2.0, uppercut[4] / compiled[4], 9);
    }

    [Fact]
    public void Earthfist_Barrage_With_No_Coefficient_Hits_For_0() =>
        Assert.All(Barrage(Ability("earthfist_barrage", "coefficient", 0)), hit => Assert.Equal(0.0, hit));

    [Theory]
    [InlineData(null, 0.0, 5)]
    [InlineData("duration_seconds", 10.3, 10)]
    [InlineData("period_seconds", 2.0, 2)]
    public void Shatter_Earths_Quake_Has_A_Tick_Each_1_Of_Its_5_3_Seconds(string? value, double amount, int ticks)
    {
        var fight = Fight([], value != null ? [Ability("shatter_earth_quake", value, amount)] : []);
        fight.Ability<ShatterEarth>().Quake.Begin(fight.Context, [fight.Enemy]);
        fight.Wait(20.0);
        Assert.Equal(ticks, fight.Ticks(1556).Count);
    }

    [Theory]
    [InlineData(null, 0.0, 80, 19.75)]
    [InlineData("strikes", 40.0, 40, 9.75)]
    [InlineData("strike_period_seconds", 0.5, 80, 39.5)]
    public void The_Sibling_Of_Wind_Strikes_80_Times_0_25_Seconds_Apart(string? value, double amount, int strikes, double seconds)
    {
        var fight = Fight([], value != null ? [Ability("sibling_of_wind", value, amount)] : []);
        fight.Ability<TwinSoulsArmyOfOne>().Sibling.Begin(fight.Context, fight.Enemy);
        fight.Wait(60.0);
        var hits = fight.Ticks(1548);
        Assert.Equal(strikes, hits.Count);
        Assert.Equal(seconds, (hits[^1].Time - hits[0].Time).TotalSeconds, 3);
    }

    [Fact]
    public void Serenitys_Heal_Of_2_2_Agility_And_0_4_A_Stack_Up_To_50_Changes()
    {
        static void Check(double none, double atTen, int most, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var serenity = fight.Ability<Serenity>();
            Assert.Equal(none, serenity.CoefficientAt(0), 9);
            Assert.Equal(atTen, serenity.CoefficientAt(10), 9);
            fight.Apply(Serenity.Stacks, stacks: 100);
            Assert.Equal(most, fight.Stacks(Serenity.Stacks));
        }
        Check(2.2, 11.0, 50);
        Check(4.4, 26.4, 60, Ability("serenity", "heal_agility_coefficient", 4.4), Ability("serenity", "heal_heal_multiplier_per_finishing_move", 0.5),
            Ability("serenity", "heal_max_stacks", 60));
    }

    [Fact]
    public void Stone_Shields_3_Stones_And_0_65_Damage_Change_Its_Auras_And_Its_Stones_Together()
    {
        static void Check(int stones, double multiplier, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var shield = fight.Ability<StoneShield>();
            var plain = Taken(fight, 1000);
            shield.Execute(fight.Context, fight.Enemy);
            Assert.Equal(stones, shield.StoneCount);
            Assert.Equal(stones, fight.Stacks(StoneShield.Stones));
            fight.Wait(2.0);
            var taken = Taken(fight, 1000);
            Assert.Equal(multiplier, taken / plain, 9);
            Assert.Equal(plain - taken, shield.MaxStoneHealth - shield.StoneHealth[^1], 6);
            Taken(fight, 1e12);
            Assert.Equal(0, shield.StoneCount);
        }
        Check(3, 0.65);
        Check(5, 0.5, Ability("stone_shield", "max_num_stones", 5), Ability("stone_shield", "incomnig_damage_multiplier", 0.5));
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(8, 8)]
    public void Stone_Shield_Hits_5_Times(int? hits, int landed)
    {
        var fight = Fight([], hits is { } amount ? [Ability("stone_shield", "hits", amount)] : []);
        fight.Cast<StoneShield>();
        fight.Wait(5.0);
        Assert.Equal(landed, fight.Ticks(1572).Count);
    }

    [Fact]
    public void Stormfalls_And_Earthfalls_2_Charges_Change_Their_Auras()
    {
        static void Check(int stormfall, int earthfall, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Ability<RisingStorm>().Execute(fight.Context, fight.Enemy);
            fight.Ability<RisingEarth>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(stormfall, fight.Stacks(RisingStorm.Stormfall));
            Assert.Equal(earthfall, fight.Stacks(RisingEarth.Earthfall));
        }
        Check(2, 2);
        Check(4, 3, Ability("rising_storm", "stormfall_charges", 4), Ability("rising_earth", "earthfall_charges", 3));
    }

    [Fact]
    public void Spirited_Strikes_30_Seconds_And_0_75_Magic_Damage_Change_Its_Aura()
    {
        static void Check(double seconds, double multiplier, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var plain = Taken(fight, 1000);
            fight.Ability<DoublePalmStrike>().Execute(fight.Context, fight.Enemy);
            Assert.Equal(seconds, fight.Hero.Auras.Get(DoublePalmStrike.Buff, fight.Now)!.Duration.TotalSeconds);
            Assert.Equal(multiplier, Taken(fight, 1000) / plain, 9);
        }
        Check(30.0, 0.75);
        Check(10.0, 0.5, Ability("double_palm_strike", "buff_seconds", 10), Ability("double_palm_strike", "magic_damage_taken", 0.5));
    }

    [Theory]
    [InlineData(null, 0.15)]
    [InlineData(3.0, 0.30)]
    [InlineData(1.0, 0.0)]
    [InlineData(0.0, -0.15)]
    public void Warden_Of_The_Temples_Dodge_Multiplier_Of_2_Scales_The_Vortexs_0_15(double? multiplier, double added)
    {
        const string Value = "talent_consumed_buffs_to_defensive_buff_durational_aoe_damage_buff_dodge_chance_multiplier";
        static double DodgeOfAVortex(StepDriver fight)
        {
            fight.Cast<SpiritPalm>();
            fight.Cast<EarthFist>();
            fight.Cast<SpiritedVortex>();
            return Dodge(fight);
        }
        EngineOverride[] lines = multiplier is { } amount
            ? [Ability("spirited_vortex", "duration", 40), Talent("warden_of_the_temple", Value, amount)]
            : [Ability("spirited_vortex", "duration", 40)];
        var plain = DodgeOfAVortex(Fight([WardenOfTheTemple.TalentId], lines));
        var enhanced = Fight([WardenOfTheTemple.TalentId], lines);
        enhanced.Apply(WardenOfTheTemple.Buff, stacks: 3);
        Assert.Equal(plain + added, DodgeOfAVortex(enhanced), 9);
        Assert.False(enhanced.Has(WardenOfTheTemple.Buff));
        Assert.Equal(40.0, enhanced.Hero.Auras.Get(SpiritedVortex.Buff, enhanced.Now)!.Duration.TotalSeconds);
        if (added != 0.0) Assert.Equal(40.0, enhanced.Hero.Auras.Get(SpiritedVortex.EnhancedDodge, enhanced.Now)!.Duration.TotalSeconds);
    }

    [Theory]
    [InlineData(null, 0.0, 1.5, 30.0)]
    [InlineData("taunt_totem_talent_increased_health_and_duration_max_health_multiplier", 3.0, 3.0, 30.0)]
    [InlineData("taunt_totem_talent_increased_health_and_duration_duration_multiplier", 2.0, 1.5, 40.0)]
    public void Shattering_Obelisks_Two_Multipliers_Of_1_5_Are_The_Siblings_Health_And_Its_20_Seconds(string? value, double amount, double health, double seconds)
    {
        static TwinSoulsBulwark Summon(StepDriver fight)
        {
            fight.Ability<TwinSoulsBulwark>().Execute(fight.Context, fight.Enemy);
            return fight.Ability<TwinSoulsBulwark>();
        }
        var plain = Summon(Fight([])).SiblingMaxHealth;
        var fight = Fight([ShatteringObelisk.TalentId], value != null ? [Talent("shattering_obelisk", value, amount)] : []);
        var bulwark = Summon(fight);
        Assert.Equal(health, bulwark.SiblingMaxHealth / plain, 9);
        Assert.Equal(seconds, fight.Hero.Auras.Get(TwinSoulsBulwark.Buff, fight.Now)!.Duration.TotalSeconds);
        fight.Wait(seconds - 0.1);
        Assert.True(bulwark.SiblingActive(fight.Now));
        fight.Wait(0.2);
        Assert.False(bulwark.SiblingActive(fight.Now));
    }

    [Fact]
    public void Forbidden_Techniques_18_Seconds_And_0_012_A_Stack_Change_Its_Damage_Reduction()
    {
        static void Check(double seconds, double reduction, params EngineOverride[] lines)
        {
            var fight = Fight([ForbiddenTechnique.TalentId], lines);
            fight.Ability<DoublePalmStrike>().Execute(fight.Context, fight.Enemy);
            fight.Wait(6.5);
            var applied = fight.Hero.Auras.Get(ForbiddenTechnique.Reduction, fight.Now)!;
            Assert.Equal(seconds, applied.Duration.TotalSeconds);
            Assert.All(applied.Modifiers, modifier => Assert.Equal(reduction, modifier.Value, 9));
        }
        const string Value = "melee_damage_immediate_self_buff_talent_damage_builder_damage_reduction_";
        Check(18.0, 0.012);
        Check(9.0, 0.05, Talent("forbidden_technique", Value + "duration", 9), Talent("forbidden_technique", Value + "per_stack", 0.05));
    }

    [Theory]
    [InlineData(null, 0.25)]
    [InlineData(0.6, 0.6)]
    public void Perfect_Storms_Chance_Of_0_25_Changes_Its_Roll(double? chance, double rolled)
    {
        var fight = Fight([PerfectStorm.TalentId], chance is { } amount ? [Talent("perfect_storm", "chance", amount)] : []);
        var procs = fight.ForceProcs(_ => null);
        fight.Ability<LashingStormkick>().Execute(fight.Context, fight.Enemy);
        Assert.Equal(rolled * (1.0 + fight.Haste()), Assert.Single(procs.ChancesOf(PerfectStorm.ProcKey)), 12);
    }

    [Fact]
    public void Earthwells_0_1_Seconds_A_Stack_Is_Serenitys_Tuned_Value()
    {
        static double Seconds(params EngineOverride[] lines)
        {
            var fight = Fight([Earthwell.TalentId], lines);
            fight.Apply(Serenity.Stacks, stacks: 10);
            fight.Ability<Serenity>().Execute(fight.Context, fight.Enemy);
            return (fight.Ability<StoneShield>().NoLossUntil - fight.Now).TotalSeconds;
        }
        Assert.Equal(1.0, Seconds(), 9);
        Assert.Equal(3.0, Seconds(Ability("serenity", "instant_self_defensive_charge_damage_soak_buff_invinsibility_duration_per_stack", 0.3)), 9);
    }

    [Fact]
    public void Debilitating_Vortexs_5_Seconds_And_0_8_Attack_Speed_Change_The_Enemys_Debuff()
    {
        static void Check(double seconds, double speed, params EngineOverride[] lines)
        {
            var fight = Fight([DebilitatingVortex.TalentId], lines);
            fight.Ability<SpiritedVortex>().Activate(fight.Context, fight.Enemy);
            Assert.Equal(speed, fight.Enemy.AttackSpeed(fight.Now), 9);
            Assert.Equal(seconds, fight.Enemy.Auras.Get(DebilitatingVortex.Debuff, fight.Now)!.Duration.TotalSeconds);
        }
        Check(5.0, 0.8);
        Check(8.0, 0.5, Talent("debilitating_vortex", "reduced_attack_speed_duration", 8),
            Talent("debilitating_vortex", "reduced_attack_speed_attack_speed_multiplier", 0.5));
    }

    [Fact]
    public void Spirit_Armors_12_Seconds_And_1_2_Armor_Change_Its_Aura()
    {
        static void Check(double seconds, double multiplier, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var applied = fight.Hero.Auras.Apply(Meiko.SpiritArmor, fight.Now);
            Assert.Equal(seconds, applied.Duration.TotalSeconds);
            Assert.Equal(multiplier, Assert.Single(applied.Modifiers).Value, 9);
        }
        Check(12.0, 1.2);
        Check(20.0, 1.5, OfMeiko("spirit_armor_seconds", 20), OfMeiko("spirit_armor_multiplier", 1.5));
    }

    [Fact]
    public void Meikos_2_Combo_Points_1_Second_Global_Cooldown_And_Dragon_Of_0_06_Are_The_Tuned_Ones()
    {
        static void Check(double comboPoints, double globalCooldown, double dragon, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            Assert.Equal(comboPoints, fight.Max(Meiko.ComboPoints));
            Assert.Equal(dragon, fight.Hero.PerkRow!.DragonMaxHealthShare);
            fight.Cast<EarthFist>();
            Assert.Equal(globalCooldown, fight.Seconds(), 3);
        }
        Check(2.0, 1.0, 0.06);
        Check(3.0, 1.5, 0.12, OfMeiko("max_resources_second", 3), OfMeiko("global_cooldown", 1.5), OfMeiko("dragon_max_health_share", 0.12));
    }

    private static MonteCarloResult Sim(Hero hero, int enemies) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100 });

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void The_Sweeps_Fight_Casts_Every_Ability_Of_Meiko(int enemies)
    {
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.None);
        var cast = new HashSet<string>();
        var dealt = new HashSet<int>();
        hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.Name);
        hero.OnDamageDealt += (in hit) => dealt.Add(hit.AbilityId);
        Sim(hero, enemies);
        Assert.Empty(hero.Abilities.OfType<MeikoAbility>().Where(ability => ability is not PerfectStormStrike).Select(ability => ability.Name).Except(cast));
        Assert.Contains(1001548, dealt);
        Assert.Contains(1001556, dealt);
    }

    [Theory]
    [MemberData(nameof(MeikoValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(MeikoValues, found => found.Record.Name == record && found.Slug == slug);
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
