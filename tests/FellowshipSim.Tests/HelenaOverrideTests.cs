using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class HelenaOverrideTests
{
    private const string EveryAbility = """
        actions=/attack
        actions+=/bash
        actions+=/taunt
        actions+=/siegebreaker
        actions+=/hold_the_line,if=cooldown.shield_slam.charges=0
        actions+=/shields_up
        actions+=/iron_wall
        actions+=/grand_melee
        actions+=/shockwave
        actions+=/shield_slam
        actions+=/shield_throw
        actions+=/sweeping_strike
        actions+=/power_strike
        actions+=/charge
        actions+=/measured_strike
        """;

    private static readonly int[] EveryTalent = [.. Helena.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Helena", PrimaryStat = 200, Stamina = 500, Armor = 1000, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => FightOf(1, talents, lines);

    private static StepDriver FightOf(int enemies, int[] talents, params EngineOverride[] lines) =>
        new StepDriver(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfHelena(string value, double amount) => new(OverrideKind.Hero, "helena", value, amount);

    private static Helena HelenaOf(StepDriver fight) => (Helena)fight.Hero;

    private static IEnumerable<TunedValue> HelenaValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Helena).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> HelenaValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in HelenaValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Shield_Slams_Toughness_Of_2_31_Strength_In_Place_Of_1_155_Raises_30_Percent_In_Place_Of_15()
    {
        static double Raised(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<ShieldSlam>();
            return HelenaOf(fight).ToughnessShare;
        }
        Assert.Equal(0.15, Raised(), 9);
        Assert.Equal(0.30, Raised(Ability("shield_slam", "toughness_melee_cleave_strength_scaler_per_hit", 2.31)), 9);
    }

    [Fact]
    public void Shields_Ups_Toughness_Of_3_85_Strength_In_Place_Of_2_31_Raises_50_Percent_In_Place_Of_30()
    {
        static double Raised(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<ShieldsUp>();
            return HelenaOf(fight).ToughnessShare;
        }
        Assert.Equal(0.30, Raised(), 9);
        Assert.Equal(0.50, Raised(Ability("shields_up", "toughness_defence_buff_strength_scaler", 3.85)), 9);
    }

    [Fact]
    public void Shockwaves_Toughness_Of_3_85_Strength_In_Place_Of_1_925_Raises_50_Percent_In_Place_Of_25()
    {
        static double Raised(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<Shockwave>();
            return HelenaOf(fight).ToughnessShare;
        }
        Assert.Equal(0.25, Raised(), 9);
        Assert.Equal(0.50, Raised(Ability("shield_slam", "toughness_melee_aoe_slow_strength_scaler_per_hit", 3.85)), 9);
    }

    [Fact]
    public void The_Barriers_12_Seconds_And_17_43_Strength_Change_Its_Aura_And_Its_Absorb_Together()
    {
        static void Check(double seconds, double coefficient, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var absorb = fight.Ability<HoldTheLine>().ApplyBarrier(fight.Context)!;
            Assert.Equal(seconds, (absorb.EndTime - fight.Now).TotalSeconds, 6);
            Assert.Equal(seconds, fight.Hero.Auras.Get(HoldTheLine.Barrier, fight.Now)!.Duration.TotalSeconds);
            Assert.Equal(coefficient * fight.MainStat() * (1.0 + fight.Expertise()), absorb.Amount, 6);
        }
        Check(12.0, 17.43);
        Check(20.0, 30.0, Ability("shield_slam", "absorb_proc_duration", 20), Ability("shield_slam", "absorb_proc_str_coefficient", 30));
    }

    [Fact]
    public void Unscarred_Soul_Scales_The_Tuned_Consumption_Of_The_Barrier_By_0_8()
    {
        static double Scaler(int[] talents, params EngineOverride[] lines) => Fight(talents, lines).Ability<HoldTheLine>().BarrierConsumptionScaler;
        var line = Ability("hold_the_line", "barrier_logged_consumption_scaler", 2.0);
        Assert.Equal(1.0, Scaler([]));
        Assert.Equal(2.0, Scaler([], line));
        Assert.Equal(0.8, Scaler([UnscarredSoul.TalentId]), 9);
        Assert.Equal(1.6, Scaler([UnscarredSoul.TalentId], line), 9);
    }

    [Fact]
    public void Martial_Commands_Party_Buff_Of_0_825_Changes_With_Its_Share_And_Toughnesss_Top_Level()
    {
        static double[] Multipliers(params EngineOverride[] lines) =>
            [.. Fight([MartialCommand.TalentId, SecondWind.TalentId], lines).Hero.Tunings.Aura(MartialCommand.PartyBuff).Modifiers.Select(modifier => modifier.Value)];
        Assert.All(Multipliers(), value => Assert.Equal(0.825, value, 9));
        Assert.All(Multipliers(Talent("martial_command", "ally_share", 1.0)), value => Assert.Equal(0.65, value, 9));
        Assert.All(Multipliers(Talent("second_wind", "physical_damage_reduction_level4", 0.5)), value => Assert.Equal(0.75, value, 9));
        Assert.Equal(0.825, MartialCommand.AllyMultiplierAtTopLevel, 9);
    }

    private static double[] SlamOnTwoEnemies(int[] talents, params EngineOverride[] lines)
    {
        var fight = FightOf(2, talents, lines);
        fight.Cast<ShieldSlam>(crit: false);
        return [.. fight.Damage<ShieldSlam>().Select(hit => hit.Value)];
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Shield_Slam_At_Twice_6_01496_Strength_Leaves_Its_Hit_On_The_Other_Enemy_With_Either_Line(bool gleamingShield)
    {
        int[] talents = gleamingShield ? [GleamingShield.TalentId] : [];
        var compiled = SlamOnTwoEnemies(talents);
        var field = SlamOnTwoEnemies(talents, Ability("shield_slam", "coefficient", 12.02992));
        var tuned = SlamOnTwoEnemies(talents, Ability("shield_slam", "strength_coefficient", 12.02992));
        Assert.Equal(2, compiled.Length);
        Assert.Equal(field, tuned);
        Assert.Equal(compiled[1], field[1], 6);
        Assert.True(field[0] > 1.5 * compiled[0]);
        if (!gleamingShield) Assert.Equal(0.758 / 6.01496, compiled[1] / compiled[0], 9);
    }

    [Fact]
    public void Shield_Slam_With_No_Coefficient_Hits_Both_Enemies_For_0() =>
        Assert.Equal([0.0, 0.0], SlamOnTwoEnemies([], Ability("shield_slam", "coefficient", 0)));

    [Theory]
    [InlineData(null, null, 8, 12.0)]
    [InlineData("duration_seconds", 24.0, 16, 24.0)]
    [InlineData("period_seconds", 3.0, 4, 12.0)]
    public void Sweeping_Strikes_Bleed_Has_A_Tick_Each_1_5_Of_Its_12_Seconds(string? value, double? amount, int ticks, double seconds)
    {
        var fight = Fight([], value != null ? [Ability("sweeping_strike_bleed", value, amount!.Value)] : []);
        fight.Ability<SweepingStrikeBleed>().ApplyTo(fight.Context, fight.Enemy);
        Assert.Equal(seconds, fight.Enemy.Auras.Get(SweepingStrikeBleed.Debuff, fight.Now)!.Duration.TotalSeconds);
        fight.Wait(30.0);
        Assert.Equal(ticks, fight.Ticks(1276).Count);
    }

    [Fact]
    public void Blood_Rallys_6_Seconds_And_5_Percent_Change_Its_Aura_And_Its_Heals_Together()
    {
        static void Check(int[] talents, int seconds, double share, params EngineOverride[] lines)
        {
            var fight = Fight(talents, lines);
            var health = fight.Context.HeroMember.Health;
            health.Lose(0.9 * health.Max, fight.Context);
            var heals = new List<double>();
            fight.Hero.OnHealingDone += (done, ability, _, _) => { if (ability?.Id == 1003098) heals.Add(done.Amount); };
            fight.StartCast<SweepingStrike>();
            Assert.Equal(seconds, fight.Hero.Auras.Get(SweepingStrike.BloodRally, fight.Now)!.Duration.TotalSeconds);
            fight.Wait(seconds + 3.0);
            Assert.Equal(seconds, heals.Count);
            Assert.All(heals, heal => Assert.Equal(share * health.Max, heal, 6));
        }
        Check([], 6, 0.05);
        Check([], 9, 0.02, Ability("sweeping_strike", "blood_rally_seconds", 9), Ability("sweeping_strike", "health_regen_percent_of_max_health", 0.02));
        Check([LingeringRush.TalentId], 12, 0.04);
        Check([LingeringRush.TalentId], 15, 0.04, Talent("lingering_rush", "improved_heal_duration", 15));
    }

    [Theory]
    [InlineData(null, 0.5)]
    [InlineData(0.8, 0.8)]
    public void Sword_And_Boards_Chance_Of_0_5_Changes_Its_Roll(double? chance, double rolled)
    {
        var fight = Fight([SwordAndBoard.TalentId], chance is { } amount ? [Talent("sword_and_board", "chance", amount)] : []);
        var procs = fight.ForceProcs(_ => null);
        fight.Cast<PowerStrike>();
        Assert.Equal(rolled, Assert.Single(procs.ChancesOf(SwordAndBoard.ProcKey)), 12);
    }

    [Theory]
    [InlineData(null, 4.0)]
    [InlineData(3.0, 6.0)]
    public void Veteran_Of_Wars_Multiplier_Of_2_Changes_The_Cooldown_Measured_Strike_Takes_Off_Shield_Throw(double? multiplier, double seconds)
    {
        var fight = Fight([], multiplier is { } amount ? [OfHelena("veteran_of_war_tooltip_multiplier", amount)] : []);
        fight.StartCast<ShieldThrow>();
        var before = fight.RechargeRemaining<ShieldThrow>();
        fight.Ability<MeasuredStrike>().Execute(fight.Context, fight.Enemy);
        Assert.Equal(seconds, before - fight.RechargeRemaining<ShieldThrow>(), 3);
    }

    [Fact]
    public void The_Dragons_Share_Of_0_06_Is_The_Tuned_One()
    {
        Assert.Equal(0.06, HelenaOf(Fight([])).PerkRow.DragonMaxHealthShare);
        Assert.Equal(0.12, HelenaOf(Fight([], OfHelena("dragon_max_health_share", 0.12))).PerkRow.DragonMaxHealthShare);
    }

    [Theory]
    [InlineData(null, null, 0.8, 0.65)]
    [InlineData("physical_damage_reduction_level4", 0.5, 0.8, 0.5)]
    [InlineData("lower_threshold_level4", 0.9, 0.8, 0.75)]
    public void Toughnesss_Fourth_Level_Of_35_Percent_From_75_Percent_Changes_The_Damage_Taken(string? value, double? amount, double share, double multiplier)
    {
        static double Taken(StepDriver fight, double toughness)
        {
            fight.Set(Helena.Toughness, toughness * 100.0);
            return fight.Context.DealDamageTo(fight.Context.HeroMember, new IncomingHit(fight.Enemy, 1, "Bolt", 1000, DamageSchool.Magic, TestFlags.NoRoll)).Amount;
        }
        EngineOverride[] lines = value != null ? [Talent("second_wind", value, amount!.Value)] : [];
        Assert.Equal(multiplier, Taken(Fight([SecondWind.TalentId], lines), share) / Taken(Fight([SecondWind.TalentId], lines), 0.0), 9);
        Assert.Equal(4, Helena.ToughnessTier(0.8));
    }

    [Theory]
    [InlineData("second_wind", "max_toughness_strength_scaler", true)]
    [InlineData("gleaming_shield", "max_stacks", false)]
    public void Second_Winds_Toughness_Is_In_Every_Build_And_Another_Talents_Value_Is_Not(string record, string value, bool isInBuild)
    {
        var line = Talent(record, value, 10);
        Assert.Equal(isInBuild, new OverrideCheck(Build([]), [line]).Problem(line) == null);
    }

    [Fact]
    public void Gleaming_Shields_Armor_Seconds_And_Stacks_Change_Its_Aura()
    {
        static void Check(double armor, double seconds, int stacks, params EngineOverride[] lines)
        {
            var fight = Fight([GleamingShield.TalentId], lines);
            var applied = fight.Hero.Auras.Apply(fight.Hero.GetTalent<GleamingShield>()!.Buff, fight.Now);
            Assert.Equal(armor, Assert.Single(applied.Modifiers).Value, 9);
            Assert.Equal(seconds, applied.Duration.TotalSeconds);
            Assert.Equal(stacks, applied.MaxStacks);
        }
        Check(30.0, 3.0, 10);
        Check(50.0, 5.0, 4, Talent("gleaming_shield", "additional_armor_per_stack", 0.05), Talent("gleaming_shield", "duration", 5),
            Talent("gleaming_shield", "max_stacks", 4));
    }

    [Fact]
    public void Shields_Ups_12_Seconds_Change_Its_Aura_And_Guarded_Veterans_Bonus_Together()
    {
        static void Check(double seconds, params EngineOverride[] lines)
        {
            var fight = Fight([GuardedVeteran.TalentId], lines);
            fight.Cast<ShieldsUp>();
            Assert.Equal(seconds, fight.Hero.Auras.Get(ShieldsUp.Buff, fight.Now)!.Duration.TotalSeconds);
            Assert.Equal(seconds, fight.Hero.Auras.Get(GuardedVeteran.ShieldsUpBonus, fight.Now)!.Duration.TotalSeconds);
        }
        Check(12.0);
        Check(20.0, Ability("shields_up", "duration", 20));
    }

    [Theory]
    [MemberData(nameof(HelenaValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(HelenaValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.Of([line]));
        Assert.NotSame(Tunings.Default, hero.Tunings);
        foreach (var enemies in new[] { 1, 9 })
        {
            var result = new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
                fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100 });
            Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
            Assert.True(double.IsFinite(result.MeanDtps!.Value) && result.MeanDtps > 0);
        }
    }
}
