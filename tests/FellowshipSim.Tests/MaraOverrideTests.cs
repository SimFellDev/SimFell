using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class MaraOverrideTests
{
    private const string EveryAbility = """
        actions=/attack
        actions+=/kick
        actions+=/shadow_ward
        actions+=/web_crack
        actions+=/stalker_step
        actions+=/matriarch_macabre
        actions+=/maiden_of_death
        actions+=/macabre_stratagem
        actions+=/final_stratagem,if=combo_points=0&energy<=100
        actions+=/widows_bite,if=buff.brooding_shadows.up&!dot.seething_poison.ticking
        actions+=/stealth_skittering_blades,if=!dot.volatile_poison.ticking&time<=15
        actions+=/stealth_backstab
        actions+=/hemorrhaging_strike,if=combo_points>=4&!dot.hemorrhage.ticking
        actions+=/queens_fang,if=combo_points>=3&(time<=8|time>=22)
        actions+=/arachnid_assault,if=combo_points>=3
        actions+=/brooding_shadows,if=!buff.brooding_shadows.up
        actions+=/widows_bite,if=energy<=120
        actions+=/skittering_blades,if=time<=15
        actions+=/backstab
        """;

    private const int SweepEnemies = 6;

    private const string FangClone = "Queen's Fang (shadowy clone)";

    private static readonly FightOptions FullSpirit = new(StartingSpirit: 100);

    private static readonly int[] EveryTalent = [.. Mara.TalentTree.Select(slot => slot.TalentId)];

    private static CharacterBuild Build(int[] talents) => new() { Hero = "Mara", PrimaryStat = 1000, Stamina = 500, Talents = [.. talents] };

    private static StepDriver Fight(int[] talents, params EngineOverride[] lines) => Fight(1, talents, lines);

    private static StepDriver Fight(int enemies, int[] talents, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(MaraValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        return new StepDriver(HeroImporter.Import(Build(talents), EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
    }

    private static EngineOverride[] Lines(params EngineOverride?[] lines) => [.. lines.OfType<EngineOverride>()];

    private static EngineOverride? Ability(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Ability, record, value, number) : null;

    private static EngineOverride? Talent(string record, string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Talent, record, value, number) : null;

    private static EngineOverride? OfHero(string value, double? amount) =>
        amount is { } number ? new(OverrideKind.Hero, "mara", value, number) : null;

    private static IEnumerable<TunedValue> MaraValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Mara).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> MaraValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in MaraValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static MonteCarloResult Sim(int[] talents, params EngineOverride[] lines)
    {
        var hero = HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility))
            .Run(SimTime.FromSeconds(30), 1, SweepEnemies, degreeOfParallelism: 1, fight: FullSpirit);
    }

    private static void AssertAura(Actor on, StepDriver fight, AuraDef aura, double seconds, int maxStacks)
    {
        var applied = on.Auras.Apply(aura, fight.Now);
        Assert.Equal(seconds, applied.Duration.TotalSeconds);
        Assert.Equal(maxStacks, applied.MaxStacks);
    }

    private static double Uncrit(StepEvent hit) => hit.IsCrit ? hit.Value / 2 : hit.Value;

    private static double Hit<T>(StepDriver fight, int points = 3) where T : Ability
    {
        fight.Set(Mara.Energy, 200);
        fight.Set(Mara.ComboPoints, points);
        fight.Cast<T>(crit: false);
        return Uncrit(fight.Damage<T>()[^1]);
    }

    private static void Bleed(StepDriver fight, int points = 1, EnemyTarget? target = null)
    {
        fight.Set(Mara.Energy, 200);
        fight.Set(Mara.ComboPoints, points);
        fight.Cast<HemorrhagingStrike>(crit: false, target);
    }

    [Theory]
    [InlineData(null, 2.0)]
    [InlineData(4.0, 4.0)]
    public void Backstabs_Combo_Points_Of_4_In_Place_Of_2_Are_The_Points_Of_A_Cast(double? gain, double points)
    {
        var fight = Fight([], Lines(Ability("backstab", "combo_point_gain", gain)));
        fight.Cast<Backstab>(crit: false);
        Assert.Equal(points, fight.Amount(Mara.ComboPoints));
    }

    [Theory]
    [InlineData(null, 20.0)]
    [InlineData(50.0, 50.0)]
    public void Backstabs_Cost_Of_50_In_Place_Of_20_Is_The_Energy_Spent_From_Stealth_Too(double? cost, double spent)
    {
        var fight = Fight([], Lines(Ability("backstab", "cost", cost)));
        fight.Cast<Backstab>();
        fight.Cast<BroodingShadows>();
        fight.Cast<StealthBackstab>();
        Assert.Equal([spent, spent], fight.Spends("Energy").Select(spend => spend.Value));
    }

    [Theory]
    [InlineData(null, null, 6.0)]
    [InlineData(3.0, null, 5.0)]
    [InlineData(0.0, 4.0, 4.0)]
    public void Stealth_Backstab_Adds_Its_Own_Combo_Points_To_Those_Of_Backstab(double? stealth, double? gain, double points)
    {
        var fight = Fight([], Lines(Ability("stealth_backstab", "stealth_combo_points", stealth), Ability("backstab", "combo_point_gain", gain)));
        fight.Cast<BroodingShadows>();
        fight.Cast<StealthBackstab>(crit: false);
        Assert.Equal(points, fight.Amount(Mara.ComboPoints));
    }

    [Theory]
    [InlineData(null, 1.4)]
    [InlineData(2.8, 2.8)]
    public void Backstabs_Multiplier_From_Behind_Of_2_8_In_Place_Of_1_4_Doubles_Its_Hit(double? multiplier, double ratio)
    {
        var unmultiplied = Hit<Backstab>(Fight([], Lines(Ability("backstab", "damage_multiplier_behind", 1))));
        Assert.Equal(ratio, Hit<Backstab>(Fight([], Lines(Ability("backstab", "damage_multiplier_behind", multiplier)))) / unmultiplied, 6);
    }

    [Theory]
    [InlineData(null, null, 1.0, 1.08 / 1.452)]
    [InlineData(2.904, null, 2.0, 1.08 / 1.452)]
    [InlineData(null, 2.904, 1.0, 2.0)]
    public void Widows_Bites_Hands_Have_A_Coefficient_Each(double? right, double? left, double first, double second)
    {
        static List<double> Hands(params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Cast<WidowsBite>(crit: false);
            return [.. fight.Damage<WidowsBite>().Select(Uncrit)];
        }
        var compiled = Hands();
        var changed = Hands(Lines(Ability("widows_bite", "right_hand_coefficient", right), Ability("widows_bite", "left_hand_coefficient", left)));
        Assert.Equal(first, changed[0] / compiled[0], 6);
        Assert.Equal(second, changed[1] / compiled[0], 6);
    }

    [Theory]
    [InlineData(null, 30.0)]
    [InlineData(50.0, 50.0)]
    public void Widows_Bites_Energy_Of_50_In_Place_Of_30_Is_Its_Gain(double? energy, double gained)
    {
        var fight = Fight([], Lines(Ability("widows_bite", "energy_gain", energy)));
        fight.Set(Mara.Energy, 0);
        fight.Cast<WidowsBite>();
        Assert.Equal(gained, fight.Gains("Energy")[0].Value, 9);
        Assert.Equal(-gained, fight.Ability<WidowsBite>().NetEnergyCost);
    }

    [Theory]
    [InlineData(null, null, 2.2 / 1.2, 2.2 / 1.2)]
    [InlineData(0.5, null, 4.0 / 1.5, 2.2 / 1.2)]
    [InlineData(null, 0.5, 2.2 / 1.2, 4.0 / 1.5)]
    public void Each_Finisher_Has_Its_Own_Damage_Per_Combo_Point(double? fang, double? assault, double fangRatio, double assaultRatio)
    {
        var lines = Lines(Ability("queens_fang", "damage_multiplier_per_combo_point", fang),
            Ability("arachnid_assault", "damage_multiplier_per_combo_point", assault));
        Assert.Equal(fangRatio, Hit<QueensFang>(Fight([], lines), 6) / Hit<QueensFang>(Fight([], lines), 1), 6);
        Assert.Equal(assaultRatio, Hit<ArachnidAssault>(Fight([], lines), 6) / Hit<ArachnidAssault>(Fight([], lines), 1), 6);
    }

    [Theory]
    [InlineData(null, 0.5)]
    [InlineData(2.0, 1.0 / 4.0)]
    public void Arachnid_Assaults_Falloff_Starts_At_The_Overridden_Number_Of_Enemies(double? threshold, double falloff)
    {
        var lines = Lines(Ability("arachnid_assault", "num_targets_damage_falloff_threshold", threshold));
        Assert.Equal(falloff, Hit<ArachnidAssault>(Fight(32, [], lines)) / Hit<ArachnidAssault>(Fight([], lines)), 6);
    }

    [Theory]
    [InlineData(null, null, 1, 15.0)]
    [InlineData(null, null, 6, 30.0)]
    [InlineData(20.0, null, 6, 38.0)]
    [InlineData(null, 5.0, 6, 42.0)]
    [InlineData(20.0, 5.0, 0, 20.0)]
    public void The_Bleeds_Seconds_Are_The_Overridden_Base_And_Seconds_Per_Combo_Point(double? baseSeconds, double? perPoint, int points, double seconds)
    {
        var fight = Fight([], Lines(Ability("hemorrhaging_strike", "base_duration", baseSeconds),
            Ability("hemorrhaging_strike", "duration_increase_per_combo_point", perPoint)));
        Assert.Equal(seconds, fight.Ability<HemorrhagingStrike>().BleedSeconds(points));
        if (points == 0) return;
        Bleed(fight, points);
        var end = fight.CompletedAt("Hemorrhaging Strike") + seconds;
        fight.WaitUntil(end - 0.1);
        Assert.True(fight.MaraOf().Hemorrhage.IsOn(fight.Enemy, fight.Context));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.MaraOf().Hemorrhage.IsOn(fight.Enemy, fight.Context));
    }

    [Theory]
    [InlineData(null, null, 5, 2.0)]
    [InlineData(1.5, null, 10, 2.0)]
    [InlineData(null, 7.0, 5, 7.0)]
    public void Hemorrhages_Period_And_Energy_Are_The_Overridden_Ones(double? period, double? energy, int ticks, double gained)
    {
        var fight = Fight([], Lines(Ability("hemorrhage", "tick_seconds", period), Ability("hemorrhage", "energy_per_tick", energy)));
        Bleed(fight);
        fight.Set(Mara.Energy, 0);
        fight.Wait(16.0);
        Assert.Equal(ticks, fight.Ticks(Hemorrhage.EffectId).Count);
        var gains = fight.Gains("Energy");
        Assert.NotEmpty(gains);
        Assert.All(gains, gain => Assert.Equal(gained, gain.Value, 9));
    }

    [Theory]
    [InlineData(null, 1.3)]
    [InlineData(1.0, 2.0)]
    [InlineData(0.0, 1.0)]
    public void Hemorrhages_Refresh_Carryover_Is_The_Overridden_Share_Of_Its_Duration(double? share, double durations)
    {
        var fight = Fight([], Lines(Ability("hemorrhage", "refresh_carryover", share)));
        fight.MaraOf().Hemorrhage.ApplyFromStrike(fight.Context, fight.Enemy, 10.0);
        fight.MaraOf().Hemorrhage.ApplyFromStrike(fight.Context, fight.Enemy, 10.0);
        Assert.Equal(10.0 * durations, fight.MaraOf().Hemorrhage.Remaining(fight.Enemy, fight.Context), 6);
    }

    [Theory]
    [InlineData(null, null, null, 2.0, 60.0, 1.2)]
    [InlineData(4.0, 20.0, 1.5, 4.0, 20.0, 1.5)]
    public void Seething_Poisons_Period_Duration_And_Bleed_Damage_Are_The_Overridden_Ones(double? tick, double? lasting, double? damage,
        double period, double duration, double multiplier)
    {
        var fight = Fight([], Lines(Ability("seething_poison", "tick_seconds", tick), Ability("seething_poison", "poison_seconds", lasting),
            Ability("seething_poison", "hemorrhage_damage", damage)));
        var mara = fight.MaraOf();
        Assert.Equal(period, mara.SeethingPoison.PeriodSeconds);
        var plain = mara.Hemorrhage.BaseDamage(fight.Context, fight.Enemy);
        mara.SeethingPoison.ApplyTo(fight.Context, fight.Enemy);
        Assert.Equal(duration, mara.SeethingPoison.Remaining(fight.Enemy, fight.Context), 6);
        Assert.Equal(multiplier, mara.Hemorrhage.BaseDamage(fight.Context, fight.Enemy) / plain, 9);
    }

    [Theory]
    [InlineData(null, null, 6, 6.0)]
    [InlineData(3.0, null, 3, 6.0)]
    [InlineData(null, 12.0, 6, 12.0)]
    public void Volatile_Poisons_Ticks_And_Seconds_Are_The_Overridden_Ones(double? count, double? longest, int ticks, double seconds)
    {
        var fight = Fight([], Lines(Ability("volatile_poison", "base_ticks", count), Ability("volatile_poison", "min_duration_seconds", longest ?? 6.0),
            Ability("volatile_poison", "max_duration_seconds", longest ?? 6.0)));
        fight.MaraOf().VolatilePoison.ApplyTo(fight.Context, fight.Enemy);
        fight.Wait(seconds + 0.5);
        var hits = fight.Ticks(VolatilePoison.EffectId);
        Assert.Equal(ticks, hits.Count);
        Assert.Equal(seconds, hits[^1].Time.TotalSeconds, 0.05);
        Assert.Single(fight.Ticks(VolatilePoison.EruptionEffectId));
    }

    [Fact]
    public void Volatile_Poison_With_0_Ticks_Applies_Nothing()
    {
        var fight = Fight([], Lines(Ability("volatile_poison", "base_ticks", 0)));
        fight.MaraOf().VolatilePoison.ApplyTo(fight.Context, fight.Enemy);
        Assert.False(fight.HasDebuff("Volatile Poison"));
        fight.Wait(9.0);
        Assert.Empty(fight.AllDamage());
    }

    [Theory]
    [InlineData(null, null, 4.0)]
    [InlineData(0.624, null, 2.0)]
    [InlineData(null, 0.624, 2.0)]
    public void Volatile_Poisons_Tick_And_Eruption_Have_A_Coefficient_Each(double? tick, double? eruption, double ratio)
    {
        var fight = Fight([], Lines(Ability("volatile_poison", "tick_coefficient", tick), Ability("volatile_poison", "eruption_coefficient", eruption)));
        fight.MaraOf().VolatilePoison.ApplyTo(fight.Context, fight.Enemy);
        fight.Wait(9.0);
        Assert.Equal(ratio, Uncrit(fight.Ticks(VolatilePoison.EruptionEffectId).Single()) / Uncrit(fight.Ticks(VolatilePoison.EffectId)[0]), 6);
    }

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(0.5, 0.5)]
    public void Caustic_Poisons_Crit_Chance_Of_0_5_In_Place_Of_1_Is_Its_Bonus(double? chance, double bonus)
    {
        Assert.Equal(bonus, Fight([], Lines(Ability("caustic_poison", "crit_chance", chance))).MaraOf().CausticPoison.CritChanceBonus);
    }

    [Theory]
    [InlineData(null, 1.15)]
    [InlineData(1.0, 1.3)]
    public void Creeping_Death_Per_Haste_Of_1_In_Place_Of_0_5_Multiplies_The_Base_Damage_Of_A_Poison(double? perHaste, double multiplier)
    {
        var fight = Fight([], Lines(OfHero("creeping_death_per_haste", perHaste), Ability("matriarch_macabre", "damage_increase_buff_damage_scaler", 1)));
        var poison = fight.MaraOf().CausticPoison;
        var plain = poison.BaseDamage(fight.Context, fight.Enemy);
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<MatriarchMacabre>();
        Assert.Equal(0.3, fight.Haste(), 9);
        Assert.Equal(multiplier, poison.BaseDamage(fight.Context, fight.Enemy) / plain, 9);
    }

    [Theory]
    [InlineData(null, 15.0)]
    [InlineData(30.0, 30.0)]
    public void Energy_Per_Second_Of_30_In_Place_Of_15_Is_The_Regeneration(double? perSecond, double rate)
    {
        var fight = Fight([], Lines(OfHero("energy_per_second", perSecond)));
        Assert.Equal(rate, fight.MaraOf().EnergyRate(fight.Now), 9);
        fight.Set(Mara.Energy, 0);
        var before = fight.MaraOf().EnergyAt(fight.Now);
        fight.Wait(4.0);
        Assert.Equal(4.0 * rate, fight.MaraOf().EnergyAt(fight.Now) - before, 6);
    }

    [Fact]
    public void Max_Resources_And_Resources_Of_Energy_And_Combo_Points_Are_The_Overridden_Ones_And_Final_Stratagem_Fills_Them()
    {
        var compiled = Fight([]);
        Assert.Equal(200.0, compiled.Max(Mara.Energy));
        Assert.Equal(200.0, compiled.Amount(Mara.Energy));
        Assert.Equal(6.0, compiled.Max(Mara.ComboPoints));
        Assert.Equal(0.0, compiled.Amount(Mara.ComboPoints));
        var changed = Fight([], Lines(OfHero("max_resources", 300), OfHero("resources", 100), OfHero("max_resources_second", 8),
            OfHero("resources_second", 2)));
        Assert.Equal(300.0, changed.Max(Mara.Energy));
        Assert.Equal(100.0, changed.Amount(Mara.Energy));
        Assert.Equal(8.0, changed.Max(Mara.ComboPoints));
        Assert.Equal(2.0, changed.Amount(Mara.ComboPoints));
        changed.Cast<FinalStratagem>();
        Assert.Equal(300.0, changed.Amount(Mara.Energy));
        Assert.Equal(8.0, changed.Amount(Mara.ComboPoints));
    }

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(2.0, 2.0)]
    public void Global_Cooldown_Of_2_Seconds_In_Place_Of_1_Is_The_Time_Of_A_Cast(double? cooldown, double seconds)
    {
        var fight = Fight([], Lines(OfHero("global_cooldown", cooldown)));
        fight.Cast<Backstab>();
        Assert.Equal(seconds, fight.Seconds(), 0.04);
    }

    [Fact]
    public void Balancing_Damage_Aura_Of_2_08_In_Place_Of_1_04_Doubles_A_Hit()
    {
        Assert.Equal(2.0, Hit<Backstab>(Fight([], Lines(OfHero("balancing_damage_aura", 2.08)))) / Hit<Backstab>(Fight([])), 6);
    }

    [Fact]
    public void Base_Health_Of_2724_In_Place_Of_1724_Adds_1000_Health()
    {
        Assert.Equal(1000.0, Fight([], Lines(OfHero("base_health", 2724))).Health() - Fight([]).Health(), 6);
    }

    [Theory]
    [InlineData(null, 18.0)]
    [InlineData(2.0, 30.0)]
    public void Predators_Rush_Multiplies_The_Regeneration_By_The_Overridden_Number(double? multiplier, double rate)
    {
        var fight = Fight([], Lines(Ability("seething_poison", "predators_rush_energy_regen", multiplier)));
        fight.MaraOf().SeethingPoison.ApplyTo(fight.Context, fight.Enemy);
        Assert.Equal(rate, fight.MaraOf().EnergyRate(fight.Now), 9);
    }

    [Theory]
    [InlineData(null, null, null, null, 10.0, 1.2, 18.0, 6.0)]
    [InlineData(20.0, 1.5, 2.0, 4.0, 20.0, 1.5, 30.0, 4.0)]
    public void Maiden_Of_Deaths_Duration_Damage_Energy_And_Combo_Points_Are_The_Overridden_Ones(double? seconds, double? damage, double? energy,
        double? points, double duration, double multiplier, double rate, double generated)
    {
        var fight = Fight([], Lines(Ability("maiden_of_death", "duration", seconds), Ability("maiden_of_death", "buff_damage", damage),
            Ability("maiden_of_death", "energy_gain_multiplier", energy), Ability("maiden_of_death", "combo_points_per_generator", points)));
        var plain = Hit<Backstab>(fight);
        fight.Cast<MaidenOfDeath>();
        Assert.Equal(duration, fight.Hero.Auras.Get(MaidenOfDeath.Buff, fight.Now)!.Duration.TotalSeconds);
        Assert.Equal(rate, fight.MaraOf().EnergyRate(fight.Now), 9);
        Assert.Equal(multiplier, Hit<Backstab>(fight, 0) / plain, 6);
        Assert.Equal(generated, fight.Amount(Mara.ComboPoints));
        fight.Set(Mara.Energy, 0);
        fight.MaraOf().GainEnergyWithMaiden(10.0, fight.Context);
        Assert.Equal(10.0 * rate / 15.0, fight.Gains("Energy")[^1].Value, 9);
    }

    [Theory]
    [InlineData(null, null, 1.2, 1.4)]
    [InlineData(1.5, null, 1.5, 1.4)]
    [InlineData(null, 2.0, 1.2, 2.0)]
    public void Maidens_Doom_Keeps_The_Overridden_Damage_Of_Maiden_Of_Death_Above_Its_Health_Threshold(double? damage, double? low, double healthy,
        double wounded)
    {
        var fight = Fight([MaidensDoom.TalentId], Lines(Ability("maiden_of_death", "buff_damage", damage),
            Talent("maidens_doom", "charged_resource_refill_self_buff_talent_increased_damage_damage_multiplier_at_low_health", low)));
        var against = fight.Ability<MaidenOfDeath>().DamageAgainst;
        Assert.Equal(healthy, against(fight.Enemy));
        fight.SetHealth(0.2);
        Assert.Equal(wounded, against(fight.Enemy));
    }

    [Theory]
    [InlineData(null, 1.2)]
    [InlineData(0.1, 1.2)]
    [InlineData(0.5, 1.4)]
    public void Maidens_Doom_Starts_At_The_Overridden_Health_Threshold(double? threshold, double multiplier)
    {
        var fight = Fight([MaidensDoom.TalentId], Lines(Talent("maidens_doom", "health_threshold", threshold)));
        fight.SetHealth(0.4);
        Assert.Equal(multiplier, fight.Ability<MaidenOfDeath>().DamageAgainst(fight.Enemy));
    }

    [Theory]
    [InlineData(null, null, null, 2, 0.5, 0.335)]
    [InlineData(4.0, 0.25, 0.6, 4, 0.25, 0.6)]
    public void Matriarch_Macabres_Clones_Power_And_Delay_Are_The_Overridden_Ones(double? count, double? share, double? each, int clones, double power,
        double delay)
    {
        var fight = Fight([], Lines(Ability("matriarch_macabre", "clones", count), Ability("matriarch_macabre", "clone_power", share),
            Ability("matriarch_macabre", "clone_delay_seconds", each)));
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<MatriarchMacabre>();
        var own = Hit<QueensFang>(fight);
        fight.Wait(3.0);
        var hits = fight.Damage(FangClone);
        Assert.Equal(clones, hits.Count);
        Assert.All(hits, hit => Assert.Equal(power, Uncrit(hit) / own, 6));
        Assert.Equal(delay, hits[0].Time.TotalSeconds - fight.CompletedAt("Queen's Fang"), 0.002);
    }

    [Theory]
    [InlineData(1.2)]
    [InlineData(0.0)]
    public void A_Clones_Hit_Is_A_Number_With_Maiden_Of_Death_Cast_After_Its_Finisher(double damage)
    {
        var fight = Fight([], Lines(Ability("maiden_of_death", "buff_damage", damage)));
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<MatriarchMacabre>();
        fight.Set(Mara.ComboPoints, 3);
        var clone = fight.MaraOf().Matriarch.KeepCast(fight.Ability<QueensFang>(), fight.Context, 1.0, 0.0);
        fight.Cast<MaidenOfDeath>();
        var numbers = fight.MaraOf().Matriarch.StrikeNumbers(fight.Context, clone, fight.Enemy);
        Assert.True(double.IsFinite(numbers.BaseDamage));
    }

    [Theory]
    [InlineData(null, null, null, 10.0, 1.2, 30.0)]
    [InlineData(15.0, 1.5, 40.0, 15.0, 1.5, 55.0)]
    public void Macabre_Stratagem_Has_Its_Own_Seconds_And_The_Overridden_Damage_Of_Matriarch_Macabre(double? seconds, double? damage, double? matriarch,
        double duration, double multiplier, double extended)
    {
        var lines = Lines(Ability("macabre_stratagem", "duration", seconds), Ability("matriarch_macabre", "damage_increase_buff_damage_scaler", damage),
            Ability("matriarch_macabre", "duration", matriarch));
        var fight = Fight([MacabreStratagemTalent.TalentId], lines);
        var plain = Hit<Backstab>(fight);
        fight.Cast<MacabreStratagem>();
        Assert.Equal(duration, fight.Hero.Auras.Get(MatriarchMacabre.Buff, fight.Now)!.Duration.TotalSeconds);
        Assert.Equal(multiplier, Hit<Backstab>(fight) / plain, 6);

        var both = Fight([MacabreStratagemTalent.TalentId], lines);
        both.Set(Hero.SpiritPoints, 100);
        both.Cast<MatriarchMacabre>();
        both.Cast<MacabreStratagem>();
        var buff = both.Hero.Auras.Get(MatriarchMacabre.Buff, both.Now)!;
        Assert.Equal(extended, (buff.ExpiresAt - buff.AppliedAt).TotalSeconds, 0.02);
    }

    [Theory]
    [InlineData(null, null, 0.0, 4.0, 0.6)]
    [InlineData(9.0, 0.3, 0.0, 9.0, 0.3)]
    [InlineData(9.0, 0.3, 2.0, 11.0, 0.3)]
    public void Shadow_Wards_Bonus_Seconds_Add_To_Its_Overridden_Duration(double? seconds, double? reduction, double bonus, double duration,
        double multiplier)
    {
        var fight = Fight([], Lines(Ability("shadow_ward", "duration", seconds), Ability("shadow_ward", "incoming_damage_reduction", reduction)));
        fight.Ability<ShadowWard>().BonusDurationSeconds = bonus;
        fight.Cast<ShadowWard>();
        var ward = fight.Hero.Auras.Get(ShadowWard.Buff, fight.Now)!;
        Assert.Equal(duration, ward.Duration.TotalSeconds);
        Assert.Equal(multiplier, Assert.Single(ward.Modifiers).Value);
    }

    [Fact]
    public void The_Seconds_Of_Stalker_Step_And_Web_Crack_Are_The_Overridden_Ones()
    {
        var compiled = Fight([]);
        AssertAura(compiled.Hero, compiled, StalkerStep.Buff, 4.0, 1);
        AssertAura(compiled.Enemy, compiled, WebCrack.Stun, 4.0, 1);
        var changed = Fight([], Lines(Ability("stalker_step", "buff_seconds", 7), Ability("web_crack", "stun_seconds", 9)));
        AssertAura(changed.Hero, changed, StalkerStep.Buff, 7.0, 1);
        AssertAura(changed.Enemy, changed, WebCrack.Stun, 9.0, 1);
    }

    [Theory]
    [InlineData(null, null, 1.5, 0.7)]
    [InlineData(3.0, 2.0, 3.0, 2.0)]
    public void Attacks_Swing_And_Brooding_Shadows_Padding_Are_The_Overridden_Seconds(double? swing, double? padding, double attack, double shadows)
    {
        var fight = Fight([], Lines(Ability("attack", "swing_timer", swing), Ability("brooding_shadows", "padding_cooldown", padding)));
        Assert.Equal(attack, fight.Ability<Attack>().BaseCooldownSeconds);
        fight.Cast<BroodingShadows>();
        fight.Wait(shadows - 0.05);
        Assert.False(fight.TryCast<BroodingShadows>().Succeeded);
        fight.Wait(0.1);
        Assert.True(fight.TryCast<BroodingShadows>().Succeeded);
    }

    [Theory]
    [InlineData(null, null, 1.4, 5.0)]
    [InlineData(2.0, 9.0, 2.0, 9.0)]
    public void Assassins_Guiles_Damage_And_Duration_Are_The_Overridden_Ones(double? damage, double? seconds, double multiplier, double duration)
    {
        var fight = Fight([AssassinsGuile.TalentId], Lines(Talent("assassins_guile", "stealth_talent_spender_increased_damage_damage_multiplier", damage),
            Talent("assassins_guile", "spender_increased_damage_duration", seconds)));
        var plain = Hit<QueensFang>(fight);
        AssertAura(fight.Hero, fight, AssassinsGuile.Buff, duration, 1);
        Assert.True(fight.Hero.Auras.Get(AssassinsGuile.Buff, fight.Now)!.Def.KeepsOnDeath);
        Assert.Equal(multiplier, Hit<QueensFang>(fight) / plain, 6);
    }

    [Theory]
    [InlineData(null, 6)]
    [InlineData(2.4, 12)]
    public void Bloodrushs_Tick_Rate_Of_2_4_In_Place_Of_1_2_Doubles_The_Ticks(double? rate, int ticks)
    {
        var fight = Fight([Bloodrush.TalentId], Lines(Talent("bloodrush", "increased_tick_rate_while_single_tick_rate_increase", rate)));
        Bleed(fight);
        fight.Wait(16.0);
        Assert.Equal(ticks, fight.Ticks(Hemorrhage.EffectId).Count);
    }

    [Theory]
    [InlineData(null, 1.2)]
    [InlineData(1.6, 1.6)]
    public void Arachnid_Onslaughts_Damage_Of_1_6_In_Place_Of_1_2_Is_Its_Multiplier_On_A_Bleeding_Enemy(double? damage, double multiplier)
    {
        var fight = Fight([ArachnidOnslaught.TalentId], Lines(Talent("arachnid_onslaught", "increased_damage_when_bleed_damage_multiplier", damage)));
        var plain = Hit<ArachnidAssault>(fight);
        Bleed(fight);
        Assert.Equal(multiplier, Hit<ArachnidAssault>(fight) / plain, 6);
    }

    [Theory]
    [InlineData(null, null, null, 0.03, 2, 1.5)]
    [InlineData(0.2, 6.0, 1.0, 0.2, 6, 1.0)]
    public void Corrosive_Spills_Chance_Duration_And_Period_Are_The_Overridden_Ones(double? odds, double? seconds, double? interval, double chance,
        int ticks, double period)
    {
        var fight = Fight([CorrosiveSpill.TalentId], Lines(Talent("corrosive_spill", "chance", odds), Talent("corrosive_spill", "duration", seconds),
            Talent("corrosive_spill", "debuff_tick_interval", interval)));
        var procs = fight.ForceProcs(key => key == CorrosiveSpill.ProcKey ? true : null);
        Hit<QueensFang>(fight, 1);
        Assert.Equal(chance, Assert.Single(procs.ChancesOf(CorrosiveSpill.ProcKey)));
        fight.Wait(8.0);
        var hits = fight.Ticks(CorrosiveSpill.DamageEffectId);
        Assert.Equal(ticks, hits.Count);
        Assert.Equal(period, (hits[1].Time - hits[0].Time).TotalSeconds, 0.05);
    }

    [Theory]
    [InlineData(null, null, 8, false)]
    [InlineData(10.0, null, 4, false)]
    [InlineData(null, 8.0, 0, true)]
    [InlineData(null, 0.0, 0, true)]
    public void Deadly_Schemes_Energy_Per_Stack_And_Maximum_Stacks_Change_The_Stacks_Of_40_Energy(double? perStack, double? limit, int stacks, bool active)
    {
        var fight = Fight([DeadlyScheme.TalentId], Lines(Talent("deadly_scheme", "resource_per_stack", perStack), Talent("deadly_scheme", "max_stack", limit)));
        Hit<QueensFang>(fight);
        Assert.Equal(stacks, fight.Stacks(DeadlyScheme.Stacks));
        Assert.Equal(active, fight.Has(DeadlyScheme.Active));
    }

    [Theory]
    [InlineData(null, 1.0, 12.0)]
    [InlineData(20.0, 1.0, 20.0)]
    public void Deadly_Schemes_Buff_Duration_And_Crit_Chance_Are_The_Overridden_Ones(double? seconds, double crit, double duration)
    {
        var fight = Fight([DeadlyScheme.TalentId], Lines(Talent("deadly_scheme", "buff_duration", seconds)));
        AssertAura(fight.Hero, fight, DeadlyScheme.Active, duration, 1);
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>();
        Assert.True(fight.Damage<QueensFang>()[^1].CritChance >= crit);
    }

    [Theory]
    [InlineData(null, 3.0)]
    [InlineData(5.0, 15.0)]
    public void Efficient_Killers_Energy_Of_5_In_Place_Of_1_Is_The_Energy_Of_Each_Combo_Point(double? each, double gained)
    {
        var fight = Fight([EfficientKiller.TalentId], Lines(Talent("efficient_killer", "energy_gain_per_combo_point", each)));
        Hit<QueensFang>(fight);
        Assert.Equal(gained, Assert.Single(fight.Gains("Energy")).Value, 9);
    }

    [Theory]
    [InlineData(null, null, null, 6, 1.72, 12.0)]
    [InlineData(3.0, 0.5, 20.0, 3, 2.5, 20.0)]
    public void Feed_The_Queens_Stacks_Damage_And_Duration_Are_The_Overridden_Ones(double? limit, double? each, double? seconds, int stacks,
        double multiplier, double duration)
    {
        var fight = Fight(8, [FeedTheQueen.TalentId], Lines(Talent("feed_the_queen", "heavy_attack_spender_damage_increase_max_stacks", limit),
            Talent("feed_the_queen", "aoe_attack_builder_talent_heavy_attack_spender_damage_increase_damage_multiplier_per_stack", each),
            Talent("feed_the_queen", "heavy_attack_spender_damage_increase_duration", seconds)));
        var plain = Hit<QueensFang>(fight);
        fight.Cast<SkitteringBlades>();
        Assert.Equal(stacks, fight.Stacks(FeedTheQueen.Buff));
        Assert.Equal(duration, fight.Hero.Auras.Get(FeedTheQueen.Buff, fight.Now)!.Duration.TotalSeconds);
        Assert.Equal(multiplier, Hit<QueensFang>(fight) / plain, 6);
    }

    [Fact]
    public void Feed_The_Queen_And_Malevolence_With_0_Stacks_Apply_Nothing()
    {
        var fight = Fight([FeedTheQueen.TalentId, Malevolence.TalentId], Lines(Talent("feed_the_queen", "heavy_attack_spender_damage_increase_max_stacks", 0),
            Talent("malevolence", "talent_damage_spenders_buff_other_spender_max_number_of_stacks", 0)));
        fight.Cast<SkitteringBlades>();
        Hit<QueensFang>(fight);
        Hit<ArachnidAssault>(fight);
        Assert.False(fight.Has(FeedTheQueen.Buff));
        Assert.False(fight.Has(Malevolence.QueensFangBuff));
        Assert.False(fight.Has(Malevolence.ArachnidAssaultBuff));
    }

    [Theory]
    [InlineData(null, null, null, 2.0, 20.0, 2)]
    [InlineData(3.0, 30.0, 4.0, 3.0, 30.0, 4)]
    public void Malevolences_Damage_Duration_And_Stacks_Are_The_Overridden_Ones(double? damage, double? seconds, double? limit, double multiplier,
        double duration, int stacks)
    {
        var fight = Fight([Malevolence.TalentId], Lines(Talent("malevolence", "talent_damage_spenders_buff_other_spender_damage_scaler", damage),
            Talent("malevolence", "talent_damage_spenders_buff_other_spender_duration", seconds),
            Talent("malevolence", "talent_damage_spenders_buff_other_spender_max_number_of_stacks", limit)));
        var plain = Hit<QueensFang>(fight);
        AssertAura(fight.Hero, fight, Malevolence.QueensFangBuff, duration, stacks);
        AssertAura(fight.Hero, fight, Malevolence.ArachnidAssaultBuff, duration, stacks);
        Assert.Equal(multiplier, Hit<QueensFang>(fight) / plain, 6);
    }

    [Theory]
    [InlineData(null, null, 4, 1.8)]
    [InlineData(2.0, 2.0, 2, 2.4)]
    public void Gushing_Bloods_Extra_Enemies_And_Bleed_Damage_Are_The_Overridden_Ones(double? extra, double? damage, int others, double multiplier)
    {
        var fight = Fight(8, [GushingBlood.TalentId], Lines(Talent("gushing_blood", "additional_max_targets", extra),
            Talent("gushing_blood", "charged_double_attack_builder_poison_bleed_multiplier", damage)));
        var mara = fight.MaraOf();
        var plain = mara.Hemorrhage.BaseDamage(fight.Context, fight.Enemy);
        mara.SeethingPoison.ApplyTo(fight.Context, fight.Enemy);
        Assert.Equal(multiplier, mara.Hemorrhage.BaseDamage(fight.Context, fight.Enemy) / plain, 9);
        fight.Cast<MaidenOfDeath>();
        Bleed(fight);
        Assert.Equal(1 + others, mara.Hemorrhage.ActiveCount(fight.Context));
    }

    private static StepDriver Poisoned(params EngineOverride[] lines)
    {
        var fight = Fight([Hemotoxin.TalentId], lines);
        fight.ForceProcs(key => key == Hemotoxin.ProcKey ? true : null);
        for (var i = 0; i < 4; i++) fight.Cast<Backstab>(crit: false);
        return fight;
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(2.0, 2)]
    [InlineData(0.0, 0)]
    public void Hemotoxins_Maximum_Stacks_Are_The_Bursts_Of_4_Backstabs(double? limit, int bursts)
    {
        var fight = Poisoned(Lines(Talent("hemotoxin", "max_stacks", limit), Talent("hemotoxin", "explosive_poison_poison_duration", 30)));
        for (var i = 0; i < 5; i++) Bleed(fight);
        Assert.Equal(bursts, fight.Ticks(Hemotoxin.BurstEffectId).Count);
    }

    [Theory]
    [InlineData(null, null, null, 1.0)]
    [InlineData(27.0, null, null, 2.0)]
    [InlineData(null, 18.0, null, 2.0)]
    [InlineData(null, null, 1.5, 2.0)]
    public void Hemotoxins_Burst_Has_The_Damage_Of_The_Overridden_Bleeds_Seconds(double? baseSeconds, double? perPoint, double? share, double ratio)
    {
        static double Burst(params EngineOverride[] lines)
        {
            var fight = Poisoned(lines);
            Bleed(fight);
            return Uncrit(fight.Ticks(Hemotoxin.BurstEffectId).Single());
        }
        var changed = Burst(Lines(Ability("hemorrhaging_strike", "base_duration", baseSeconds),
            Ability("hemorrhaging_strike", "duration_increase_per_combo_point", perPoint),
            Talent("hemotoxin", "bleed_to_poison_damage_multiplier", share)));
        Assert.Equal(ratio, changed / Burst(), 6);
    }

    [Theory]
    [InlineData(null, null, 6)]
    [InlineData(3.0, null, 3)]
    [InlineData(null, 18.0, 12)]
    public void Hemotoxins_Period_And_Duration_Change_The_Ticks_Of_Its_Poison(double? period, double? seconds, int ticks)
    {
        var fight = Fight([Hemotoxin.TalentId], Lines(Talent("hemotoxin", "explosive_poison_poison_tick_interval", period),
            Talent("hemotoxin", "explosive_poison_poison_duration", seconds)));
        fight.ForceProcs(key => key == Hemotoxin.ProcKey ? true : null);
        fight.Cast<Backstab>();
        fight.Wait(20.0);
        Assert.Equal(ticks, fight.Ticks(Hemotoxin.PoisonEffectId).Count);
    }

    [Theory]
    [InlineData(null, null, null, 3, 0.07)]
    [InlineData(0.08, 0.04, 0.5, 3, 0.16)]
    [InlineData(0.08, 0.04, null, 3, 0.1)]
    public void Red_Ledgers_Crit_Chances_And_Limit_Are_The_Overridden_Ones(double? first, double? further, double? limit, int bleeding, double added)
    {
        var fight = Fight(bleeding, [RedLedger.TalentId], Lines(Talent("red_ledger", "additional_haste", first),
            Talent("red_ledger", "additional_haste_per_additional_target", further), Talent("red_ledger", "max_threshold", limit)));
        var before = fight.CritChance();
        foreach (var enemy in fight.Enemies()) Bleed(fight, target: enemy);
        Assert.Equal(added, fight.CritChance() - before, 9);
    }

    [Theory]
    [InlineData(null, null, 0.2, 10.0)]
    [InlineData(0.6, 25.0, 0.6, 25.0)]
    public void The_Proc_Chances_Of_Seething_Burst_And_Venomous_Delight_And_Its_Energy_Are_The_Overridden_Ones(double? odds, double? energy,
        double chance, double gained)
    {
        var fight = Fight([SeethingBurst.TalentId, VenomousDelight.TalentId], Lines(Talent("seething_burst", "aoe_damage_proc_chance", odds),
            Talent("venomous_delight", "energy_added", energy)));
        var procs = fight.ForceProcs(key => key == SeethingBurst.ProcKey || key == VenomousDelight.ProcKey ? true : null);
        fight.Set(Mara.Energy, 0);
        fight.MaraOf().SeethingPoison.ApplyTo(fight.Context, fight.Enemy);
        fight.Wait(2.1);
        Assert.Equal(chance, Assert.Single(procs.ChancesOf(SeethingBurst.ProcKey)));
        Assert.Equal([0.1, 0.1], procs.ChancesOf(VenomousDelight.ProcKey));
        Assert.All(fight.Gains("Energy"), gain => Assert.Equal(gained, gain.Value, 9));
    }

    [Theory]
    [InlineData(null, 0.3)]
    [InlineData(0.8, 0.8)]
    public void Caustic_Wounds_Chance_Of_0_8_In_Place_Of_0_3_Is_The_Chance_Of_A_Backstab(double? odds, double chance)
    {
        var fight = Fight([CausticWounds.TalentId], Lines(Talent("caustic_wounds", "proc_chance", odds)));
        var procs = fight.ForceProcs(_ => null);
        Bleed(fight);
        fight.Cast<Backstab>();
        Assert.Equal(chance, Assert.Single(procs.ChancesOf(CausticWounds.ProcKey)));
    }

    [Theory]
    [InlineData(null, 1.8)]
    [InlineData(4.0, 12.0)]
    public void Sinners_Prides_Seconds_Of_4_In_Place_Of_0_6_Are_The_Reduction_Of_Each_Combo_Point(double? each, double reduction)
    {
        var fight = Fight([SinnersPride.TalentId], Lines(Talent("sinners_pride", "seconds_per_combo_point", each)));
        fight.Cast<MaidenOfDeath>();
        fight.Set(Mara.ComboPoints, 3);
        var before = fight.RechargeRemaining<MaidenOfDeath>() + fight.Seconds();
        fight.Cast<QueensFang>();
        Assert.Equal(reduction, before - fight.RechargeRemaining<MaidenOfDeath>() - fight.Seconds(), 0.01);
    }

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(2.0, 2.0)]
    public void Punctures_Crit_Chance_Is_The_Overridden_Bonus_Of_Widows_Bite(double? chance, double bonus)
    {
        var fight = Fight([Puncture.TalentId], Lines(Talent("puncture", "increased_crit_chance_additional_crit_chance", chance)));
        Assert.Equal(bonus, fight.Ability<WidowsBite>().CritChanceBonus);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_Sweeps_Fight_Casts_Every_Ability(bool everyTalent)
    {
        var cast = Sim(everyTalent ? EveryTalent : []).Casts.Select(at => at.Name).ToHashSet();
        var abilities = HeroImporter.Import(Build([])).Abilities.OfType<MaraAbility>().Select(ability => ability.Name).ToList();
        Assert.Equal(18, abilities.Count);
        Assert.Equal([everyTalent ? FinalStratagem.AbilityName : MacabreStratagem.AbilityName], abilities.Except(cast));
    }

    [Theory]
    [MemberData(nameof(MaraValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(MaraValues, found => found.Record.Name == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        foreach (var talents in new[] { EveryTalent, [] })
        {
            var result = Sim(talents, line);
            Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
        }
    }
}
