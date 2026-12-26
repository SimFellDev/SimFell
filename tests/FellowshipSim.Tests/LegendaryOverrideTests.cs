using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;
using UnfoldingDoom = FellowshipSim.Core.Heroes.Aeona.Abilities.UnfoldingDoom;

namespace FellowshipSim.Tests;

public class LegendaryOverrideTests
{
    private const string EveryMeikoFinisher = """
        actions=/twin_souls_bulwark
        actions+=/serenity
        actions+=/earthfist_barrage
        actions+=/lashing_stormkick
        actions+=/rising_storm
        actions+=/rising_earth
        actions+=/shatter_earth,if=time>20
        actions+=/earth_fist,if=buff.kick_technique.up&buff.stormfall.up
        actions+=/spirit_palm,if=buff.kick_technique.up
        actions+=/wind_kick,if=buff.fist_technique.up&buff.earthfall.up
        actions+=/spirit_palm,if=buff.fist_technique.up
        actions+=/wind_kick,if=buff.palm_technique.up
        actions+=/spirit_palm,if=!buff.spirited_vortex.up|!buff.spirited_strikes.up
        actions+=/wind_kick,if=!buff.stormfall.up
        actions+=/earth_fist
        """;

    private static readonly IReadOnlyList<TunedValue> LegendaryValues = [.. TunedValues.All.Where(value => value.Kind == OverrideKind.Legendary)];

    private static CharacterBuild Build(string hero, params int[] legendaries) =>
        new() { Name = "x", Hero = hero, PrimaryStat = 200, Stamina = 500, Armor = 1000, LegendaryItemIds = [.. legendaries] };

    private static StepDriver Fight(CharacterBuild build, params EngineOverride[] lines) => FightOf(1, build, lines);

    private static StepDriver FightOf(int enemies, CharacterBuild build, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Null(new OverrideCheck(build, [line]).Problem(line)));
        return new StepDriver(HeroImporter.Import(build, EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
    }

    private static EngineOverride Legendary(string record, string value, double amount) => new(OverrideKind.Legendary, record, value, amount);

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static double Stat(StepDriver fight, StatType type) => fight.Context.MemberStat(fight.Context.HeroMember, type);

    private static double SecondsOf(StepDriver fight, AuraDef aura) => fight.Hero.Auras.Get(aura, fight.Now)!.Duration.TotalSeconds;

    [Theory]
    [InlineData(null, null, 2)]
    [InlineData(4.0, null, 4)]
    [InlineData(null, 3.0, 4)]
    [InlineData(4.0, 3.0, 6)]
    public void Explosivos_2_Charges_Add_To_The_Overridden_Charges_Of_Apocalypse(double? most, double? charges, int held)
    {
        EngineOverride?[] lines =
        [
            most is { } value ? Legendary("explosivo", "casted_placed_aoe_talent_added_charges_max_charges", value) : null,
            charges is { } own ? Ability("apocalypse", "charges", own) : null,
        ];
        Assert.Equal(held, Fight(Build("Ardeos", Explosivo.ChestItemId), [.. lines.OfType<EngineOverride>()]).Charges<Apocalypse>());
    }

    [Theory]
    [InlineData(null, 0, 4, 0.5)]
    [InlineData("duration", 24, 8, 0.5)]
    [InlineData("duration", 0, 0, 0.0)]
    [InlineData("period", 6, 2, 0.5)]
    [InlineData("direct_damage_scale", 2, 4, 2.0)]
    public void Explosivos_Burn_Of_12_Seconds_And_3_Second_Ticks_Deals_0_5_Of_The_Hit(string? value, double amount, int ticks, double share)
    {
        var fight = Fight(Build("Ardeos", Explosivo.ChestItemId), value != null ? [Legendary("explosivo", value, amount)] : []);
        fight.Cast<Apocalypse>(crit: false);
        fight.Wait(30.0);
        var dealt = fight.Damage(Explosivo.DamageName);
        Assert.Equal(ticks, dealt.Count);
        Assert.Equal(share, dealt.Sum(tick => tick.Value) / fight.Damage<Apocalypse>()[0].Value, 6);
    }

    [Theory]
    [InlineData(null, 0, 3, 0.28)]
    [InlineData("duration", 12, 6, 0.28)]
    [InlineData("duration", 0, 0, 0.0)]
    [InlineData("tick_interval", 3, 2, 0.28)]
    [InlineData("damage_to_dot_damage_multiplier", 1, 3, 1.0)]
    public void Vexiras_Venom_Of_6_Seconds_And_2_Second_Ticks_Deals_0_28_Of_The_Crit(string? value, double amount, int ticks, double share)
    {
        var build = Build("Mara", VexirasVenom.LegsItemId);
        var fight = new StepDriver(HeroImporter.Import(build, EngineOverrides.Of(value != null ? [Legendary("vexiras_venom", value, amount)] : []))).WithoutDamageSpread();
        fight.Hero.Stats.BonusHaste -= fight.Haste();
        fight.Set(Mara.ComboPoints, 3);
        fight.Cast<QueensFang>(crit: true);
        fight.Wait(20.0);
        var dealt = fight.Ticks(2364);
        Assert.Equal(ticks, dealt.Count);
        Assert.Equal(share, dealt.Sum(tick => tick.Value) / fight.Damage<QueensFang>().Single().Value, 6);
    }

    [Theory]
    [InlineData(6, 2, 2.0)]
    [InlineData(12, 3, 4.0)]
    public void A_Refresh_Of_Vexiras_Venom_Spreads_The_Ticks_Left_Over_The_Tuned_Ticks(double duration, double interval, double ticks)
    {
        var tuned = Tunings.Of(EngineOverrides.Of([Legendary("vexiras_venom", "duration", duration), Legendary("vexiras_venom", "tick_interval", interval)]))
            .Of<VexirasVenom.Tuning>();
        Assert.Equal((100 * ticks + 900) / (duration / interval), VexirasVenom.RefreshedTick(100, 900, ticks * interval, interval, 0, tuned), 9);
    }

    [Theory]
    [InlineData(null, 2.2)]
    [InlineData(1.0, 5.0)]
    public void Frostwyrms_Spites_0_3_A_Stack_Changes_Cold_Snap_And_Its_Extra_Hits(double? perStack, double multiplier)
    {
        double[] Hits(int stacks)
        {
            var fight = FightOf(3, Build("Rime", FrostwyrmsSpite.HeadItemId),
                perStack is { } value ? [Legendary("frostwyrms_spite", "stack_buff_for_instant_single_damage_instant_single_damage_damage_per_stack", value)] : []);
            if (stacks > 0) fight.Apply(FrostwyrmsSpite.Buff, stacks);
            fight.Cast<ColdSnap>(crit: false);
            return [fight.Damage<ColdSnap>().Single().Value, .. fight.Ticks(2265).Where(hit => !hit.IsCrit).Select(hit => hit.Value)];
        }
        var plain = Assert.Single(Hits(0));
        Assert.All(Hits(4), hit => Assert.Equal(multiplier, hit / plain, 6));
    }

    [Theory]
    [InlineData(null, 0, 40, 20, 2.0)]
    [InlineData("damage_multiplier", 5, 40, 20, 5.0)]
    [InlineData("stacks_consumed", 30, 40, 10, 2.0)]
    [InlineData("buff_max_stacks", 25, 25, 5, 2.0)]
    public void Thundering_Vortex_Spends_20_Of_40_Stacks_For_Twice_The_Damage(string? value, double amount, int most, int left, double multiplier)
    {
        EngineOverride[] lines = value != null ? [Legendary("thundering_vortex", value, amount)] : [];
        double FirstHit(int stacks, out int kept)
        {
            var fight = Fight(Build("Tariq", ThunderingVortex.ChestItemId), lines);
            fight.Cast<ThunderCall>();
            if (stacks > 0) fight.Apply(ThunderingVortex.Buff, stacks);
            Assert.Equal(Math.Min(stacks, most), fight.Stacks(ThunderingVortex.Buff));
            var before = fight.Damage<ChainLightning>().Count;
            fight.TryCast<ChainLightning>();
            kept = fight.Stacks(ThunderingVortex.Buff);
            fight.Wait(2.0);
            var hit = fight.Damage<ChainLightning>()[before];
            return hit.IsCrit ? hit.Value / fight.Hero.CritMultiplier(fight.Now) : hit.Value;
        }
        var plain = FirstHit(0, out _);
        Assert.Equal(multiplier, FirstHit(100, out var kept) / plain, 6);
        Assert.InRange(kept, left, left + 5);
    }

    [Theory]
    [InlineData(null, null, 250)]
    [InlineData(200.0, null, 250)]
    [InlineData(200.0, 60.0, 60)]
    [InlineData(null, 60.0, 60)]
    public void Carrion_Onslaughts_250_Stacks_Win_Over_The_Overridden_Maximum_Of_Owed_In_Blood(double? own, double? limit, int most)
    {
        EngineOverride?[] lines =
        [
            own is { } stacks ? Ability("owed_in_blood", "max_stacks", stacks) : null,
            limit is { } raised ? Legendary("carrion_onslaught", "instant_aoe_with_buff_damage_and_orbs_new_max_stack_limit", raised) : null,
        ];
        var fight = Fight(Build("Gunde", CarrionOnslaught.LegsItemId), [.. lines.OfType<EngineOverride>()]);
        fight.GundeOf().CollectFeathers(fight.Context, 300);
        fight.Wait(1.0);
        Assert.Equal(most, fight.Stacks(OwedInBlood.Buff));
    }

    [Fact]
    public void Carrion_Onslaughts_3_Stacks_A_Feather_And_10_Feathers_Each_2_Seconds_Change()
    {
        static void Check(int[] left, double period, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Gunde", CarrionOnslaught.LegsItemId), lines);
            fight.Remove(OwedInBlood.Buff);
            fight.Apply(OwedInBlood.Buff, stacks: 84);
            fight.Cast<OwedInBlood>();
            fight.Cast<BloodArc>();
            var arc = fight.CompletedAt("Blood Arc");
            for (var drop = 0; drop < left.Length; drop++)
            {
                fight.WaitUntil(Math.Max(fight.Seconds(), arc + drop * period + 0.1));
                Assert.Equal(left[drop], fight.Stacks(CarrionOnslaught.Feathers));
            }
        }
        Check([18, 8, 0], 2.0);
        Check([22, 2, 0], 5.0, Legendary("carrion_onslaught", "dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_stacks_per_orb", 2),
            Legendary("carrion_onslaught", "dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_orbs_per_period", 20),
            Legendary("carrion_onslaught", "dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_period", 5));
        Check([0], 2.0, Legendary("carrion_onslaught", "dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_orbs_per_period", 0));
    }

    [Fact]
    public void Fortress_In_The_Sands_Has_Solar_Shields_Tuned_Duration_And_Its_Own_0_8()
    {
        static void Check(double seconds, double taken, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Xavian", FortressInTheSands.LegsItemId), lines);
            var plain = Stat(fight, StatType.IncomingDamageMultiplier);
            fight.Cast(((Xavian)fight.Hero).SolarShield);
            Assert.Equal(seconds, SecondsOf(fight, FortressInTheSands.Reduction));
            Assert.Equal(taken, Stat(fight, StatType.IncomingDamageMultiplier) / plain, 9);
        }
        Check(8.0, 0.8);
        Check(20.0, 0.5, Ability("solar_shield", "buff_duration", 20), Legendary("fortress_in_the_sands", "reduction_incoming_damage_multiplier", 0.5));
    }

    [Theory]
    [InlineData(null, 0, 5, 0.4)]
    [InlineData("extra_targets", 2, 3, 0.4)]
    [InlineData("extra_targets", 0, 1, 0.4)]
    [InlineData("share_of_hit", 2, 5, 2.0)]
    public void Razor_Crash_Deals_0_4_Of_The_First_Hit_To_11_Extra_Targets(string? value, double amount, int hits, double share)
    {
        var fight = FightOf(5, Build("Helena", RazorCrash.ChestItemId), value != null ? [Legendary("razor_crash", value, amount)] : []);
        fight.Cast<ShieldThrow>(crit: false);
        fight.Wait(0.5);
        var shrapnel = fight.Ticks(2357);
        Assert.Equal(hits, shrapnel.Count);
        Assert.All(shrapnel, hit => Assert.Equal(share, hit.Value / fight.Damage<ShieldThrow>()[0].Value, 6));
    }

    [Theory]
    [InlineData(null, 1.1)]
    [InlineData(1.5, 1.5)]
    public void Blood_Of_The_Undying_Raises_The_Logged_Health_Below_Its_1_1_By_The_Tuned_Factor(double? multiplier, double factor)
    {
        var build = Build("Xavian", SolarGlare.ChestItemId);
        build.MaxHealth = 110_000;
        var fight = Fight(build, multiplier is { } value ? [Legendary("legendary_stats", "blood_of_the_undying_max_health", value)] : []);
        Assert.Equal(100_000, fight.Hero.Stats.LoggedMaxHealth!.Value, 6);
        Assert.Equal(100_000 * factor, fight.Health(), 6);
    }

    [Fact]
    public void Each_Legendary_Gives_1_1_Cooldown_Recovery_And_0_1_Main_Stat()
    {
        static void Check(double recovery, double mainStat, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Rime", SkandisDecree.LegsItemId), lines);
            Assert.Equal(recovery, fight.Hero.CooldownRecovery(fight.Now), 9);
            Assert.Equal(mainStat, fight.MainStat() / Fight(Build("Rime")).MainStat(), 9);
        }
        Check(1.1, 1.1);
        Check(1.2, 1.5, Legendary("legendary_stats", "strand_of_eternity_recovery", 1.2), Legendary("legendary_stats", "mote_of_creation_primary_stat", 0.5));
    }

    [Fact]
    public void Legendary_Stats_Are_In_The_Build_Of_A_Legendary_Alone()
    {
        var line = Legendary("legendary_stats", "strand_of_eternity_recovery", 1.2);
        Assert.Null(new OverrideCheck(Build("Rime", SkandisDecree.LegsItemId), [line]).Problem(line));
        Assert.Equal("Legendary Stats is not in this build", new OverrideCheck(Build("Rime"), [line]).Problem(line)!.Text, ignoreCase: true);
        var applied = Assert.Single(OverrideCheck.Applied(Build("Rime", SkandisDecree.LegsItemId), [line])!);
        Assert.Equal(1.1, applied.Default);
    }

    [Fact]
    public void Chrono_Trigger_Scales_The_Overridden_Unfolding_Doom()
    {
        static void Check(double seconds, double cooldown, double crit, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Aeona", ChronoTrigger.ChestItemId), lines);
            var aeona = (Aeona)fight.Hero;
            aeona.UnfoldingDoom.Execute(fight.Context, fight.Enemy);
            Assert.Equal(seconds, fight.Enemy.Auras.Get(UnfoldingDoom.Debuff, fight.Now)!.Duration.TotalSeconds, 6);
            Assert.Equal(cooldown, aeona.UnfoldingDoom.Cooldown.TotalSeconds, 3);
            Assert.Equal(crit, aeona.TimeShard.ExtraCritChance(fight.Enemy, fight.Now));
        }
        Check(15.0, 30.0, 1.0);
        Check(30.0, 30.0, 1.0, Ability("unfolding_doom", "debuff_seconds", 40));
        Check(20.0, 15.0, 0.0, Ability("unfolding_doom", "debuff_seconds", 40), Ability("unfolding_doom", "cooldown", 60),
            Legendary("chrono_trigger", "ability_damage_increase_duration_multiplier", 0.5), Legendary("chrono_trigger", "ability_damage_increase_cooldown_multiplier", 0.25),
            Legendary("chrono_trigger", "ability_damage_increase_casted_single_target_projectile_additional_crit_chance", 0));
    }

    [Theory]
    [InlineData(null, 2.4)]
    [InlineData(0.5, 1.5)]
    public void Chrono_Triggers_0_8_Of_A_Tick_Interval_Changes_The_Time_Between_Splinters(double? multiplier, double seconds)
    {
        var fight = Fight(Build("Aeona", ChronoTrigger.ChestItemId), multiplier is { } value ? [Legendary("chrono_trigger", "tick_interval_multiplier", value)] : []);
        var aeona = (Aeona)fight.Hero;
        aeona.UnfoldingDoom.Execute(fight.Context, fight.Enemy);
        aeona.EchoesOfRuin.Execute(fight.Context, fight.Enemy);
        fight.Wait(9.0);
        var ticks = fight.Ticks(2616);
        Assert.Equal(seconds, (ticks[1].Time - ticks[0].Time).TotalSeconds * (1.0 + fight.Haste()), 1);
    }

    [Fact]
    public void Dryads_Haven_Has_Safe_Havens_Tuned_Duration_And_Its_Own_0_1_Reduction()
    {
        static void Check(double seconds, double reduction, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Sylvie", DryadsHaven.LegsItemId), lines);
            ((Sylvie)fight.Hero).SafeHaven.Execute(fight.Context, fight.Enemy);
            Assert.Equal(seconds, SecondsOf(fight, DryadsHaven.Reduction));
            Assert.Equal(reduction, Stat(fight, StatType.PhysicalDamageReduction), 9);
            Assert.Equal(reduction, Stat(fight, StatType.MagicDamageReduction), 9);
        }
        Check(15.0, 0.1);
        Check(30.0, 0.5, Ability("safe_haven", "duration", 30), Legendary("dryads_haven", "increased_damage_reduction_damage_reduction_multiplier", 0.5));
    }

    [Theory]
    [InlineData(null, 0.8)]
    [InlineData(0.5, 0.5)]
    public void Solar_Glares_0_8_Damage_Taken_From_A_Blinded_Enemy_Changes(double? multiplier, double taken)
    {
        var fight = Fight(Build("Xavian", SolarGlare.ChestItemId),
            multiplier is { } value ? [Legendary("solar_glare", "damage_reduction_incoming_damage_multiplier", value)] : []);
        double Taken() => fight.Context.DealDamageTo(fight.Context.HeroMember, new IncomingHit(fight.Enemy, 1, "Bolt", 1000, DamageSchool.Magic, TestFlags.NoRoll)).Amount;
        var plain = Taken();
        fight.Apply(SolarGlare.Debuff, on: fight.Enemy);
        Assert.Equal(taken, Taken() / plain, 6);
    }

    [Theory]
    [InlineData(null, 0.98)]
    [InlineData(0.1, 0.6)]
    [InlineData(1.0, 0.0)]
    public void Everlasting_Spirits_0_005_A_Stack_Changes_The_Damage_Taken_Down_To_0(double? perStack, double taken)
    {
        var fight = Fight(Build("Meiko", EverlastingSpirit.LegsItemId),
            perStack is { } value ? [Legendary("everlasting_spirit", "instant_self_defensive_talent_damage_reduction_less_heal_damage_multiplier_per_stack", value)] : []);
        fight.Apply(Serenity.Stacks, stacks: 4);
        fight.Cast<Serenity>();
        Assert.Equal(taken, Assert.Single(fight.Hero.Auras.Get(EverlastingSpirit.Buff, fight.Now)!.Modifiers).Value, 9);
        Assert.Equal(9.0, SecondsOf(fight, EverlastingSpirit.Buff));
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(2.0, 2)]
    [InlineData(0.0, 1)]
    public void Grossly_Incandescents_5_Swift_Reprievals_Change(double? stacks, int needed)
    {
        var fight = Fight(Build("Xavian", GrosslyIncandescent.HeadItemId), stacks is { } value ? [Legendary("grossly_incandescent", "number_of_stacks", value)] : []);
        var xavian = (Xavian)fight.Hero;
        for (var spent = 1; spent <= needed; spent++)
        {
            Assert.False(fight.Has(Core.Heroes.Xavian.Abilities.OmegaReprieval.Buff));
            xavian.GrantSwiftReprieval(fight.Context);
            xavian.BrilliantFlash.Execute(fight.Context, fight.Enemy);
        }
        Assert.True(fight.Has(Core.Heroes.Xavian.Abilities.OmegaReprieval.Buff));
        Assert.False(fight.Has(GrosslyIncandescent.Buff));
    }

    [Theory]
    [InlineData(null, 4)]
    [InlineData(9.0, 9)]
    [InlineData(0.0, 0)]
    public void Unrelenting_Thickets_4_Vines_Change(double? spawned, int vines)
    {
        var fight = Fight(Build("Sylvie", UnrelentingThicket.HeadItemId), spawned is { } value ? [Legendary("unrelenting_thicket", "number_turrets_spawned", value)] : []);
        var sylvie = (Sylvie)fight.Hero;
        sylvie.IronleafWard.Execute(fight.Context, fight.Enemy);
        Assert.Equal(vines, sylvie.Garden.Vines(fight.Now));
    }

    private static readonly Dictionary<string, AuraDef> Auras = new()
    {
        ["carrion_onslaught"] = CarrionOnslaught.Buff,
        ["drenched_in_blood"] = DrenchedInBlood.Buff,
        ["earthen_skin"] = EarthenSkin.Buff,
        ["everlasting_spirit"] = EverlastingSpirit.Buff,
        ["executioners_grin"] = ExecutionersGrin.Buff,
        ["frostwyrms_spite"] = FrostwyrmsSpite.Buff,
        ["harmonizing_refractions"] = HarmonizingRefractions.Buff,
        ["lonesome_song"] = LonesomeSong.Buff,
        ["razor_crash"] = RazorCrash.AgonizingWound,
        ["resplendent_dawn"] = ResplendentDawn.Buff,
        ["shimmer"] = Shimmer.Debuff,
        ["slayers_mosh"] = SlayersMosh.Debuff,
        ["solar_glare"] = SolarGlare.Debuff,
    };

    [Theory]
    [InlineData("carrion_onslaught", "dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_duration", 12.0)]
    [InlineData("drenched_in_blood", "buff_duration", 8.0)]
    [InlineData("earthen_skin", "buff_after_destroyed_duration", 60.0)]
    [InlineData("everlasting_spirit", "instant_self_defensive_talent_damage_reduction_less_heal_duration", 9.0)]
    [InlineData("executioners_grin", "buff_duration", 8.0)]
    [InlineData("frostwyrms_spite", "stack_buff_for_instant_single_damage_buff_duration", 15.0)]
    [InlineData("harmonizing_refractions", "talent_spirit_proc_buff_next_rune_spender_increased_power_duration", 18.0)]
    [InlineData("lonesome_song", "self_buff_duration", 0.5)]
    [InlineData("razor_crash", "first_hit_aoe_damage_debuff_duration", 5.0)]
    [InlineData("resplendent_dawn", "reduced_cast_time_buff_duration", 9.0)]
    [InlineData("shimmer", "increased_incoming_damage_debuff_duration", 9.0)]
    [InlineData("slayers_mosh", "move_to_location_aoe_damage_talent_target_extra_ink_damage_duration", 6.0)]
    [InlineData("solar_glare", "damage_reduction_duration", 5.0)]
    public void Each_Aura_Has_The_Overridden_Seconds(string record, string value, double seconds)
    {
        var legendary = Catalog.AllLegendaries.Single(found => AplNames.Slug(found.Name) == record);
        var build = Build(legendary.HeroName, legendary.ItemIds[0]);
        double Seconds(params EngineOverride[] lines)
        {
            var fight = Fight(build, lines);
            fight.Apply(Auras[record]);
            return SecondsOf(fight, Auras[record]);
        }
        Assert.Equal(seconds, Seconds());
        Assert.Equal(25.0, Seconds(Legendary(record, value, 25)));
    }

    public static TheoryData<string> LegendaryExamplesOfTheDocs =>
    [
        .. File.ReadAllLines(Path.Combine(TestPaths.RepositoryRoot, "docs", "SIMULATING.md"))
            .Select(line => Regex.Match(line, @"^\| `legendary` .*`(?<line>override\.[^`]+)`").Groups["line"].Value).Where(line => line.Length > 0),
    ];

    [Fact]
    public void The_Docs_Have_1_Legendary_Example() => Assert.Single(LegendaryExamplesOfTheDocs);

    [Theory]
    [MemberData(nameof(LegendaryExamplesOfTheDocs))]
    public void The_Legendary_Example_Of_The_Docs_Is_A_Line_Without_A_Problem(string text)
    {
        var line = EngineOverrideLine.Parse(text);
        Assert.Contains(Catalog.AllLegendaries, legendary => new OverrideCheck(Build(legendary.HeroName, legendary.ItemIds[0]), [line]).Problem(line) == null);
    }

    public static TheoryData<string, string> LegendaryValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in LegendaryValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    private static readonly HashSet<string> PeriodsAndStacksThatBreakAFightAt0 =
    [
        "CarrionOnslaught.dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_period",
        "CarrionOnslaught.instant_aoe_with_buff_damage_and_orbs_new_max_stack_limit",
        "ChronoTrigger.tick_interval_multiplier",
        "Explosivo.period",
        "FromTheShadows.tick_period_multiplier",
        "VexirasVenom.tick_interval",
    ];

    private static SimcProfile SweepProfile(Type record)
    {
        var legendary = Catalog.AllLegendaries.FirstOrDefault(found => found.GetType() == record) ?? new SolarGlare();
        var profile = SimProfile.Load(Path.Combine(TestPaths.RepositoryRoot, "profiles", "winter-reset", $"winter-reset_{legendary.HeroName.ToLowerInvariant()}.simc")).Profile;
        profile.Build.LegendaryItemIds.Clear();
        profile.Build.LegendaryItemIds.Add(legendary.ItemIds[0]);
        return profile with
        {
            ActionList = legendary switch
            {
                CarrionOnslaught => DefaultActionLists.Read(legendary.HeroName, DefaultActionLists.DefaultName)!
                    .Replace("actions+=/reign_in_blood", "actions+=/owed_in_blood,if=buff.owed_in_blood.stack>=30\nactions+=/reign_in_blood", StringComparison.Ordinal),
                { HeroName: "Meiko" } => MeikoOverrideTests.EveryAbility,
                _ => DefaultActionLists.Read(legendary.HeroName, DefaultActionLists.DefaultName)!,
            },
        };
    }

    private static Task<SimResult> Sim(SimcProfile profile, params EngineOverride[] lines) =>
        new LocalSimEngine().SimulateAsync(profile, new SimSettings(6, 45, TargetCount: 4, DegreeOfParallelism: 1, StartingSpirit: 100, Overrides: lines));

    private static TunedValue ValueOf(string record, string slug) => Assert.Single(LegendaryValues, found => found.Record.Name == record && found.Slug == slug);

    [Theory]
    [MemberData(nameof(LegendaryValueNames))]
    public async Task Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = ValueOf(record, slug);
        var raised = 1.5 * value.Defaults[0];
        var line = Legendary(record, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        var profile = SweepProfile(value.Record);
        Assert.Null(new OverrideCheck(profile.Build, [line]).Problem(line));
        var result = await Sim(profile, line);
        Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
    }

    [Theory]
    [MemberData(nameof(LegendaryValueNames))]
    public async Task Each_Value_At_0_Changes_The_Fight_Or_Names_Its_Line(string record, string slug)
    {
        var profile = SweepProfile(ValueOf(record, slug).Record);
        if (PeriodsAndStacksThatBreakAFightAt0.Contains($"{record}.{slug}"))
        {
            var problem = await Assert.ThrowsAsync<SimEngineException>(() => Sim(profile, Legendary(record, slug, 0)));
            Assert.EndsWith($"legendary.{record}.{slug}=0", problem.Message);
            return;
        }
        static string Text(SimResult result) => JsonSerializer.Serialize(result with { Overrides = null }, JsonSerializerOptions.Web);
        Assert.NotEqual(Text(await Sim(profile)), Text(await Sim(profile, Legendary(record, slug, 0))));
    }
}
