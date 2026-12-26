using System.Text.RegularExpressions;
using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.CommonAbilities;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;
using WeaponAbility = FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests;

public class GearOverrideTests
{
    private const string Customization = "FellowshipSim.Core.Customization.";

    private static readonly IReadOnlyList<TunedValue> GearValues =
        [.. TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(Customization, StringComparison.Ordinal) && value.Kind is not (OverrideKind.Legendary or OverrideKind.Gem))];

    private static CharacterBuild Build(string hero, params BuildEntry[] augmentations) =>
        new() { Name = "x", Hero = hero, PrimaryStat = 200, Stamina = 500, Armor = 1000, Augmentations = [.. augmentations] };

    private static CharacterBuild WithGlyph(int id, int rank = 1) =>
        new() { Name = "x", Hero = "Rime", PrimaryStat = 200, Stamina = 500, Glyphs = [new(id, rank)] };

    private static CharacterBuild WithRelic(int itemId) =>
        new() { Name = "x", Hero = "Rime", PrimaryStat = 200, Stamina = 500, Relic1ItemId = itemId };

    private static CharacterBuild WithWeapon(int abilityId) =>
        new() { Name = "x", Hero = "Rime", PrimaryStat = 200, Stamina = 500, WeaponAbilityId = abilityId };

    private static StepDriver Fight(CharacterBuild build, params EngineOverride[] lines) => FightOf(1, build, lines);

    private static StepDriver FightOf(int enemies, CharacterBuild build, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Null(new OverrideCheck(build, [line]).Problem(line)));
        return new StepDriver(HeroImporter.Import(build, EngineOverrides.Of(lines)), enemyCount: enemies).WithoutDamageSpread();
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Aspect(string record, string value, double amount) => new(OverrideKind.Aspect, record, value, amount);

    private static EngineOverride Sigil(string record, string value, double amount) => new(OverrideKind.Sigil, record, value, amount);

    private static EngineOverride Enchant(string record, string value, double amount) => new(OverrideKind.ProtectiveEnchant, record, value, amount);

    private static EngineOverride Glyph(string record, string value, double amount) => new(OverrideKind.Glyph, record, value, amount);

    private static EngineOverride Relic(string record, string value, double amount) => new(OverrideKind.Relic, record, value, amount);

    private static double Stat(StepDriver fight, StatType type) => fight.Context.MemberStat(fight.Context.HeroMember, type);

    private static double SecondsOf(StepDriver fight, AuraDef aura) => fight.Hero.Auras.Get(aura, fight.Now)!.Duration.TotalSeconds;

    private static double Taken(StepDriver fight, double amount, DamageSchool school = DamageSchool.Magic) =>
        fight.Context.DealDamageTo(fight.Context.HeroMember, new IncomingHit(fight.Enemy, 1, "Bolt", amount, school, TestFlags.NoRoll)).Amount;

    [Theory]
    [InlineData(1, null, 0.04)]
    [InlineData(4, null, 0.11)]
    [InlineData(1, 0.5, 0.5)]
    [InlineData(4, 0.5, 0.5)]
    public void Amethyst_Splinters_Share_Of_0_04_To_0_11_By_Rank_Is_The_Overridden_One_At_Each_Rank(int rank, double? amount, double share)
    {
        var fight = Fight(Build("Rime", new BuildEntry(AmethystSplinters.AspectId, rank)),
            amount is { } value ? [Aspect("amethyst_splinters", "debuff_damage_percentage", value)] : []);
        fight.Cast<FrostBolt>(crit: true);
        fight.Wait(20.0);
        Assert.Equal(share, fight.Ticks(101).Sum(tick => tick.Value) / fight.Damage<FrostBolt>()[0].Value, 6);
    }

    [Theory]
    [InlineData(null, 0, 4)]
    [InlineData("duration_seconds", 12, 6)]
    [InlineData("tick_period_seconds", 4, 2)]
    [InlineData("duration_seconds", 0, 0)]
    public void Amethyst_Splinters_8_Seconds_And_2_Second_Ticks_Change_The_Ticks_And_Keep_The_Total(string? value, double amount, int ticks)
    {
        var fight = Fight(Build("Rime", new BuildEntry(AmethystSplinters.AspectId, 4)), value != null ? [Aspect("amethyst_splinters", value, amount)] : []);
        fight.Cast<FrostBolt>(crit: true);
        fight.Wait(20.0);
        var dealt = fight.Ticks(101);
        Assert.Equal(ticks, dealt.Count);
        Assert.Equal(ticks > 0 ? 0.11 : 0.0, dealt.Sum(tick => tick.Value) / fight.Damage<FrostBolt>()[0].Value, 6);
    }

    [Theory]
    [InlineData(null, 1.4)]
    [InlineData(1.0, 2.0)]
    public void Diamond_Strikes_0_4_A_Stack_Changes_Its_Second_Hit(double? amount, double ratio)
    {
        var fight = Fight(Build("Rime", new BuildEntry(DiamondStrike.AspectId, 1)),
            amount is { } value ? [Aspect("diamond_strike", "damage_per_amplify_stack", value)] : []);
        fight.ForceProcs(key => key == DiamondStrike.ProcKey ? true : null);
        fight.Cast<FrostBolt>(crit: false);
        fight.Cast<FrostBolt>(crit: false);
        fight.Wait(1.0);
        var beams = fight.Ticks(96);
        Assert.Equal(ratio, beams[1].Value * (beams[0].IsCrit ? 2 : 1) / (beams[0].Value * (beams[1].IsCrit ? 2 : 1)), 6);
    }

    [Fact]
    public void Martial_Initiatives_1_1_Main_Stat_0_85_Damage_Taken_And_0_1_Of_The_Cooldown_Change_Its_Aura()
    {
        static void Check(double mainStat, double taken, double seconds, params EngineOverride[] lines)
        {
            var build = Build("Rime", new BuildEntry(MartialInitiative.AspectId, 1));
            build.WeaponAbilityId = WeaponAbility.IciclesOfAnzhyr.AbilityId;
            var fight = Fight(build, lines);
            var plain = fight.MainStat();
            fight.Cast<WeaponAbility.IciclesOfAnzhyr>();
            Assert.Equal(mainStat, fight.MainStat() / plain, 9);
            Assert.Equal(taken, Stat(fight, StatType.IncomingDamageMultiplier), 9);
            Assert.Equal(seconds, SecondsOf(fight, MartialInitiative.Buff), 6);
        }
        Check(1.1, 0.85, 4.0);
        Check(1.5, 0.5, 20.0, Aspect("martial_initiative", "buff_primary_stat", 1.5), Aspect("martial_initiative", "buff_damage_taken", 0.5),
            Aspect("martial_initiative", "buff_weapon_cooldown_to_duration", 0.5));
    }

    [Theory]
    [InlineData(null, 0.375)]
    [InlineData(0.5, 0.0625)]
    public void Vengeful_Souls_3_Procs_A_Minute_Set_The_Chance_Of_Its_First_Roll_At_An_Eighth_Of_Them(double? rate, double chance)
    {
        var fight = Fight(Build("Rime", new BuildEntry(VengefulSoul.SigilId, 1)), rate is { } value ? [Sigil("vengeful_soul", "procs_per_minute", value)] : []);
        var procs = fight.ForceProcs(key => key == VengefulSoul.ProcKey ? true : null);
        fight.Cast<FrostBolt>(crit: true);
        fight.Wait(1.0);
        Assert.Equal(chance, procs.ChancesOf(VengefulSoul.ProcKey)[0], 9);
    }

    [Fact]
    public void Hunters_Focus_Of_2_5_Stacks_In_Place_Of_5_Is_A_Problem()
    {
        var line = Sigil("hunters_focus", "max_stacks", 2.5);
        Assert.Equal("'2.5' is not a whole number", new OverrideCheck(Build("Rime", new BuildEntry(HuntersFocus.SigilId, 1)), [line]).Problem(line)!.Text);
    }

    [Theory]
    [InlineData(1, null, 4, 8.0, 5)]
    [InlineData(4, null, 16, 8.0, 5)]
    [InlineData(1, 60.0, 60, 20.0, 2)]
    [InlineData(4, 60.0, 60, 20.0, 2)]
    public void Hunters_Focus_4_To_16_Haste_Rating_8_Seconds_And_5_Stacks_Are_The_Overridden_Ones(int rank, double? rating, double haste, double seconds, int stacks)
    {
        var fight = Fight(Build("Rime", new BuildEntry(HuntersFocus.SigilId, rank)), rating is { } value
            ? [Sigil("hunters_focus", "additional_haste_rating", value), Sigil("hunters_focus", "duration_seconds", seconds), Sigil("hunters_focus", "max_stacks", stacks)]
            : []);
        var plain = Stat(fight, StatType.HasteRating);
        for (var cast = 0; cast < 7; cast++) fight.Cast<FrostBolt>();
        Assert.Equal(stacks, fight.Stacks(HuntersFocus.Buff));
        Assert.Equal(seconds, SecondsOf(fight, HuntersFocus.Buff));
        Assert.Equal(haste * stacks, Stat(fight, StatType.HasteRating) - plain, 9);
    }

    [Theory]
    [InlineData(null, 5, 15.0)]
    [InlineData(2.0, 2, 30.0)]
    public void Hidden_Powers_5_Stacks_And_15_Seconds_Change(double? needed, int casts, double seconds)
    {
        var fight = Fight(Build("Rime", new BuildEntry(HiddenPower.SigilId, 1)), needed is { } value
            ? [Sigil("hidden_power", "stacks_needed", value), Sigil("hidden_power", "buff_seconds", seconds)]
            : []);
        fight.ForceProcs(key => key == HiddenPower.ProcKey ? true : null);
        for (var cast = 1; cast < casts; cast++) fight.Cast<FrostBolt>();
        Assert.False(fight.Has(HiddenPower.Revealed));
        fight.Cast<FrostBolt>();
        Assert.Equal(seconds, SecondsOf(fight, HiddenPower.Revealed));
        Assert.False(fight.Has(HiddenPower.Stack));
    }

    [Theory]
    [InlineData(null, 20)]
    [InlineData(3.0, 3)]
    public void Seized_Opportunitys_20_Critical_Strikes_Change(double? needed, int crits)
    {
        var fight = Fight(Build("Rime", new BuildEntry(SeizedOpportunity.SigilId, 1)), needed is { } value ? [Sigil("seized_opportunity", "crits_needed", value)] : []);
        for (var hit = 1; hit < crits; hit++) fight.Ability<FrostBolt>().DealDamage(fight.Context, fight.Enemy, forcedCrit: true);
        Assert.False(fight.Has(SeizedOpportunity.Buff));
        fight.Ability<FrostBolt>().DealDamage(fight.Context, fight.Enemy, forcedCrit: true);
        Assert.True(fight.Has(SeizedOpportunity.Buff));
    }

    [Theory]
    [InlineData(null, 0.25, 20.0)]
    [InlineData(0.5, 0.5, 2.0)]
    public void The_Beetles_0_25_Of_A_Hit_Above_0_4_Of_Health_Each_20_Seconds_Changes(double? reduction, double taken, double seconds)
    {
        var fight = Fight(Build("Rime", new BuildEntry(TheBeetle.ProtectiveEnchantId)), reduction is { } value
            ? [Enchant("the_beetle", "damage_reduction", value), Enchant("the_beetle", "cooldown_seconds", seconds)]
            : []);
        var hit = 0.5 * fight.Context.HeroMember.Health.Max;
        double Reduced()
        {
            var amount = Taken(fight, hit);
            fight.Context.HeroMember.Health.Restore(amount, fight.Context);
            return 1.0 - amount / hit;
        }
        Assert.Equal(taken, Reduced(), 6);
        fight.Wait(seconds - 0.5);
        Assert.Equal(0.0, Reduced(), 6);
        fight.Wait(1.0);
        Assert.Equal(taken, Reduced(), 6);
    }

    [Theory]
    [InlineData("Rime", null, 0.1, 12.0)]
    [InlineData("Rime", "dps_max_health_share", 0.3, 12.0)]
    [InlineData("Aeona", null, 0.06, 8.0)]
    [InlineData("Aeona", "aeona_max_health_share", 0.3, 8.0)]
    public void The_Dragons_Absorb_Has_The_Tuned_Share_Of_Its_Hero(string hero, string? value, double share, double seconds)
    {
        var build = Build(hero, new BuildEntry(TheDragon.ProtectiveEnchantId));
        var fight = Fight(build, value != null ? [Enchant("the_dragon", value, share)] : []);
        var trigger = fight.Hero.Abilities.Single(ability => ability.Id == TheDragon.TriggerAbilityIdOf(fight.Hero.Record.Id));
        fight.Context.BeginCast(fight.Hero, trigger, fight.Enemy, force: true);
        fight.Wait(0.01);
        var absorb = Assert.Single(fight.Context.HeroMember.Absorbs, found => found.EffectId == 2854);
        Assert.Equal(share, absorb.Amount / fight.Context.HeroMember.Health.Max, 6);
        Assert.Equal(seconds, (absorb.EndTime - fight.Now).TotalSeconds, 1);
    }

    [Fact]
    public void The_Wolfs_And_The_Dunes_Auras_Have_The_Tuned_Numbers_Of_Their_Hero()
    {
        static void Check(double wolf, double seconds, double dune, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Rime", new BuildEntry(TheWolf.ProtectiveEnchantId), new BuildEntry(TheDune.ProtectiveEnchantId)), lines);
            var heroId = fight.Hero.Record.Id;
            foreach (var trigger in new[] { TheWolf.TriggerAbilityIdOf(heroId), TheDune.TriggerAbilityIdOf(heroId) })
            {
                fight.Context.BeginCast(fight.Hero, fight.Hero.Abilities.Single(ability => ability.Id == trigger), fight.Enemy, force: true);
                fight.Wait(0.01);
            }
            Assert.Equal(seconds, SecondsOf(fight, TheWolf.Buff));
            Assert.Equal(wolf, Assert.Single(fight.Hero.Auras.Get(TheWolf.Buff, fight.Now)!.Modifiers).Value);
            Assert.Equal(dune, Assert.Single(fight.Hero.Auras.Get(TheDune.BuffOf(heroId)!, fight.Now)!.Modifiers).Value);
        }
        Check(0.85, 12.0, 0.6);
        Check(0.5, 20.0, 0.25, Enchant("the_wolf", "big_incoming_damage_multiplier", 0.5), Enchant("the_wolf", "duration", 20),
            Enchant("the_dune", "magical_incoming_damage_multiplier", 0.25));
    }

    [Theory]
    [InlineData(null, 1.25)]
    [InlineData(1.5, 1.5)]
    public void The_Oak_Raises_The_Armor_Below_The_Builds_1_25_Times_By_The_Tuned_Factor(double? multiplier, double factor)
    {
        var fight = Fight(Build("Xavian", new BuildEntry(TheOak.ProtectiveEnchantId)), multiplier is { } value ? [Enchant("the_oak", "armor_multiplier", value)] : []);
        Assert.Equal(800.0, fight.Hero.Stats.Armor, 9);
        Assert.Equal(800.0 * factor, Stat(fight, StatType.Armor), 9);
    }

    [Theory]
    [InlineData(null, 3.0, 0.0)]
    [InlineData(10.0, 10.0, 0.5)]
    public void The_Mountains_3_Seconds_And_Its_0_Damage_Taken_Change(double? immune, double seconds, double taken)
    {
        var fight = Fight(Build("Rime", new BuildEntry(TheMountain.ProtectiveEnchantId)), immune is { } value
            ? [Enchant("the_mountain", "immune_seconds", value), Enchant("the_mountain", "immunity_damage_multiplier", taken)]
            : []);
        fight.Context.Deaths = true;
        var health = fight.Context.HeroMember.Health;
        health.Lose(health.Max * 2, fight.Context);
        Assert.False(health.IsDead);
        Assert.Equal(seconds, SecondsOf(fight, TheMountain.Immunity));
        Assert.Equal(taken, Stat(fight, StatType.DamageMitigationScale));
    }

    [Theory]
    [InlineData("Aeona", "Unfolding Doom", "aeona_reduced_cooldown_in_seconds", 45, 40, 25)]
    [InlineData("Helena", "Shields Up", "reduced_cooldown_in_seconds", 30, 27, 10)]
    public void The_Tower_Takes_The_Tuned_Seconds_Off_A_Cooldown(string hero, string ability, string value, double without, double with, double changed)
    {
        double Cooldown(params EngineOverride[] lines) => Fight(Build(hero, new BuildEntry(TheTower.ProtectiveEnchantId)), lines).Ability(ability).Cooldown.TotalSeconds;
        Assert.Equal(with, Cooldown(), 6);
        Assert.Equal(changed, Cooldown(Enchant("the_tower", value, without - changed)), 6);
    }

    [Theory]
    [InlineData(1, null, 0.025, 4.0)]
    [InlineData(4, null, 0.1, 4.0)]
    [InlineData(1, 0.3, 0.3, 9.0)]
    [InlineData(4, 0.3, 0.3, 9.0)]
    public void The_Tricksters_Critical_Chance_By_Rank_And_4_Seconds_Are_The_Overridden_Ones(int rank, double? chance, double crit, double seconds)
    {
        var fight = Fight(WithGlyph(TheTrickster.GlyphId, rank), chance is { } value
            ? [Glyph("the_trickster", "additional_crit_chance", value), Glyph("the_trickster", "duration", seconds)]
            : []);
        fight.FillResources();
        var plain = fight.CritChance();
        fight.Cast("Ice Comet");
        Assert.Equal(crit, fight.CritChance() - plain, 9);
        Assert.Equal(seconds, SecondsOf(fight, TheTrickster.Buff));
    }

    [Theory]
    [InlineData(1, null, 6)]
    [InlineData(4, null, 3)]
    [InlineData(1, 2.0, 2)]
    [InlineData(4, 1.0, 1)]
    public void The_Vehement_Erupts_At_The_Tuned_Count_Of_Basic_Abilities(int rank, double? threshold, int casts)
    {
        var fight = Fight(WithGlyph(TheVehement.GlyphId, rank), threshold is { } value ? [Glyph("the_vehement", "counter_threshold", value)] : []);
        for (var cast = 0; cast < 2 * casts; cast++) fight.Cast<FrostBolt>();
        fight.Wait(2.0);
        Assert.Equal(2, fight.Ticks(3193).Count);
    }

    [Fact]
    public void The_Mystics_1_2_Percent_For_Each_3_Percent_Of_Spirit_Changes()
    {
        static void Check(double power, params EngineOverride[] lines)
        {
            var fight = Fight(WithGlyph(TheMystic.GlyphId, 4), lines);
            fight.Hero.Stats.BonusSpirit += 0.3 - fight.Spirit();
            Assert.Equal(power, fight.Hero.AbilityDamageMultiplier(fight.Ability("Ice Comet"), fight.Now), 9);
        }
        Check(1.12);
        Check(1.6, Glyph("the_mystic", "power_values_per_spirit_amount_in_percentage", 4), Glyph("the_mystic", "spirit_amount_per_power_in_percentage", 2));
        Check(1.04, Glyph("the_mystic", "spirit_threshold", 0.1));
    }

    [Theory]
    [InlineData(null, 1.333)]
    [InlineData(0.1, 0.1)]
    public void The_Wayfarers_Most_Seconds_Win_Over_Its_Least_Seconds(double? most, double reduction)
    {
        var fight = Fight(WithGlyph(TheWayfarer.GlyphId, 1), most is { } value ? [Glyph("the_wayfarer", "max_reduction_seconds", value)] : []);
        fight.FillResources();
        fight.Hero.Auras.Apply(TheWayfarer.OnCooldown, fight.Now);
        var before = fight.Hero.Auras.Get(TheWayfarer.OnCooldown, fight.Now)!.ExpiresAt;
        fight.Cast<BurstingIce>();
        Assert.Equal(reduction, (before - fight.Hero.Auras.Get(TheWayfarer.OnCooldown, fight.Now)!.ExpiresAt).TotalSeconds, 3);
    }

    [Theory]
    [InlineData(null, 1250)]
    [InlineData(2.0, 2000)]
    public void Covetous_Greeds_1_25_Times_Changes_The_Gems_Power(double? multiplier, double power)
    {
        var build = WithRelic(CovetousGreed.RelicItemId);
        build.GemPower = new() { [GemColor.Ruby] = 1000 };
        Assert.Equal(power, Fight(build, multiplier is { } value ? [Relic("covetous_greed", "gem_power_bonus", value)] : []).GemPower(GemColor.Ruby));
    }

    [Fact]
    public void Gilded_Broachs_1_05_Main_Stat_And_Its_Heal_Of_0_4_Below_0_2_Of_Health_Change()
    {
        static void Check(double mainStat, double health, double lost, params EngineOverride[] lines)
        {
            var fight = Fight(WithRelic(GildedBroach.RelicItemId), lines);
            var plain = Fight(WithRelic(0));
            Assert.Equal(mainStat, fight.MainStat() / plain.MainStat(), 9);
            var member = fight.Context.HeroMember.Health;
            member.Lose(member.Max * lost, fight.Context);
            Assert.Equal(health, member.Current / member.Max, 6);
        }
        Check(1.05, 0.4, 0.6);
        Check(1.05, 0.5, 0.9);
        Check(1.5, 0.6, 0.6, Relic("gilded_broach", "power_scaler", 1.5), Relic("gilded_broach", "health_threshold", 0.5), Relic("gilded_broach", "heal_max_health_fraction", 0.2));
    }

    [Theory]
    [InlineData(null, 4)]
    [InlineData(6.0, 6)]
    [InlineData(1.0, 1)]
    [InlineData(0.0, 0)]
    public void Natures_Furys_4_Hits_Change(double? amount, int hits)
    {
        var fight = FightOf(8, WithWeapon(WeaponAbility.NaturesFury.AbilityId), amount is { } value ? [Ability("natures_fury", "hits", value)] : []);
        fight.Cast<WeaponAbility.NaturesFury>();
        fight.Wait(5.0);
        Assert.Equal(hits, fight.Damage<WeaponAbility.NaturesFury>().Count);
    }

    [Fact]
    public void Icicles_Of_Anzhyrs_3_Waves_And_Its_Curse_Each_3_Seconds_Change()
    {
        static void Check(int waves, double period, double curse, params EngineOverride[] lines)
        {
            var fight = Fight(WithWeapon(WeaponAbility.IciclesOfAnzhyr.AbilityId), lines);
            fight.Cast<WeaponAbility.IciclesOfAnzhyr>(crit: false);
            fight.Wait(30.0);
            var ticks = fight.Ticks(2286);
            Assert.Equal(waves, fight.Damage<WeaponAbility.IciclesOfAnzhyr>().Count);
            Assert.Equal(period, (ticks[1].Time - ticks[0].Time).TotalSeconds * (1.0 + fight.Haste()), 2);
            Assert.Equal(curse, ticks.First(tick => !tick.IsCrit).Value / (fight.MainStat() * fight.Hero.DamageScale(fight.Now) * (1.0 + fight.Expertise())), 6);
        }
        Check(3, 3.0, 0.384);
        Check(5, 6.0, 1.0, Ability("icicles_of_anzhyr", "aoe_number_of_volleys", 5), Ability("icicles_of_anzhyr", "debuff_tick_interval", 6),
            Ability("icicles_of_anzhyr", "curse_coefficient", 1));
    }

    [Theory]
    [InlineData(null, 5)]
    [InlineData(2.0, 2)]
    [InlineData(0.0, 0)]
    public void Sahrils_Wraths_5_Stacks_Change(double? most, int stacks)
    {
        var fight = FightOf(7, WithWeapon(WeaponAbility.SahrilsWrath.AbilityId), most is { } value ? [Ability("sahrils_wrath", "buff_max_stacks", value)] : []);
        fight.Cast<WeaponAbility.SahrilsWrath>();
        Assert.Equal(stacks, fight.Stacks(WeaponAbility.SahrilsWrath.SunderingWrath));
    }

    [Theory]
    [InlineData(null, 1.3)]
    [InlineData(1.0, 2.0)]
    public void Twilight_Skybolts_0_3_A_Stack_Changes_Its_Second_Bolt(double? bonus, double multiplier)
    {
        var fight = Fight(WithWeapon(WeaponAbility.TwilightSkybolt.AbilityId), bonus is { } value ? [Ability("twilight_skybolt", "power_charge_bonus_per_stack", value)] : []);
        fight.Cast<WeaponAbility.TwilightSkybolt>(crit: false);
        fight.Cast<WeaponAbility.TwilightSkybolt>(crit: false);
        var bolts = fight.Damage<WeaponAbility.TwilightSkybolt>();
        Assert.Equal(multiplier, bolts[1].Value / bolts[0].Value, 6);
    }

    [Fact]
    public void Voidbringers_Touch_With_A_Cap_Of_0_Deals_No_Damage()
    {
        var fight = Fight(WithWeapon(WeaponAbility.VoidbringersTouch.AbilityId), Ability("voidbringers_touch", "max_damage_coefficient", 0));
        fight.Cast<WeaponAbility.VoidbringersTouch>();
        fight.Wait(20.0);
        Assert.Empty(fight.Damage<WeaponAbility.VoidbringersTouch>());
    }

    [Fact]
    public void The_Common_Abilities_Read_Their_Tuned_Values()
    {
        static void Check(double seconds, double taken, double healed, double globalCooldown, params EngineOverride[] lines)
        {
            var fight = Fight(Build("Rime"), lines);
            var plain = Taken(fight, 100);
            fight.Cast<ObsidianSkin>();
            Assert.Equal(seconds, SecondsOf(fight, ObsidianSkin.Buff));
            Assert.Equal(taken, Taken(fight, 100) / plain, 9);
            var health = fight.Context.HeroMember.Health;
            health.Lose(health.Current - 1, fight.Context);
            fight.Cast<Rejuvenate>();
            Assert.Equal(healed, (health.Current - 1) / health.Max, 6);
            Assert.Equal(globalCooldown, fight.Ability<ConjurePortal>().GlobalCooldownSeconds);
        }
        Check(9.0, 0.7, 0.4, 1.5);
        Check(20.0, 0.25, 0.6, 3.0, Ability("obsidian_skin", "buff_seconds", 20), Ability("obsidian_skin", "incoming_damage_multiplier", 0.25),
            Ability("rejuvenate", "max_health_fraction", 0.6), Ability("conjure_portal", "global_cooldown", 3));
    }

    [Fact]
    public void Anchors_0_667_Second_Cast_And_Revives_300_Second_Cooldown_Are_Fields_And_No_Row()
    {
        var fight = Fight(Build("Rime"), Ability("anchor", "cast_time", 2), Ability("revive", "cooldown", 60));
        Assert.Equal(2.0, fight.Ability<Anchor>().CastTime.TotalSeconds);
        Assert.Equal(60.0, fight.Ability<Revive>().Cooldown.TotalSeconds);
        Assert.Equal(0.667, Fight(Build("Rime")).Ability<Anchor>().CastTime.TotalSeconds);
        Assert.Equal(300.0, Fight(Build("Rime")).Ability<Revive>().Cooldown.TotalSeconds);
        Assert.DoesNotContain(TunedValues.All, value => value.Kind == OverrideKind.Ability && value.Slug is ("cast_time_seconds" or "cooldown_seconds"));
    }

    [Theory]
    [InlineData(1, 0.04)]
    [InlineData(4, 0.11)]
    public void The_Result_Names_The_Default_Of_The_Equipped_Rank(int rank, double compiled)
    {
        var applied = Assert.Single(OverrideCheck.Applied(Build("Rime", new BuildEntry(AmethystSplinters.AspectId, rank)),
            [Aspect("amethyst_splinters", "debuff_damage_percentage", 0.5)])!);
        Assert.Equal(compiled, applied.Default);
        Assert.Equal(0.5, applied.Amount);
    }

    public static TheoryData<string> GearExamplesOfTheDocs =>
    [
        .. File.ReadAllLines(Path.Combine(TestPaths.RepositoryRoot, "docs", "SIMULATING.md"))
            .Select(line => Regex.Match(line, @"^\| `(aspect|sigil|protective_enchant|glyph|relic|weapon)` .*`(?<line>override\.[^`]+)`").Groups["line"].Value)
            .Where(line => line.Length > 0),
    ];

    [Fact]
    public void The_Docs_Have_An_Example_Of_Each_Of_The_6_Kinds_Of_Gear() => Assert.Equal(6, GearExamplesOfTheDocs.Count);

    [Theory]
    [MemberData(nameof(GearExamplesOfTheDocs))]
    public void Each_Gear_Example_Of_The_Docs_Is_A_Line_Without_A_Problem(string text)
    {
        var line = EngineOverrideLine.Parse(text);
        Assert.Contains(OverrideBuilds.WithEveryRecord("Rime"), build => new OverrideCheck(build, [line]).Problem(line) == null);
    }

    [Theory]
    [InlineData("natures_fury", "hits", WeaponAbility.NaturesFury.AbilityId)]
    [InlineData("icicles_of_anzhyr", "aoe_number_of_volleys", WeaponAbility.IciclesOfAnzhyr.AbilityId)]
    public async Task Ten_Thousand_Hits_Sim_And_One_More_Is_A_Problem(string record, string value, int weaponAbilityId)
    {
        var build = WithWeapon(weaponAbilityId);
        async Task<SimResult> Sim(double hits) => await new LocalSimEngine().SimulateAsync(new SimcProfile(build, $"actions=/{record}"),
            new SimSettings(1, 30, DegreeOfParallelism: 1, Overrides: [Ability(record, value, hits)]));
        Assert.True(double.IsFinite((await Sim(10_000)).MeanDps));
        var problem = await Assert.ThrowsAsync<SimEngineException>(() => Sim(10_001));
        Assert.Contains("'10001' is not a whole number from 0 to 10000", problem.Message);
    }

    private static readonly Dictionary<Type, int> WeaponOf = Catalog.AllWeapons.ToDictionary(
        weapon => HeroImporter.Import(WithWeapon(weapon.WeaponAbilityId)).WeaponAbility!.GetType(), weapon => weapon.WeaponAbilityId);

    private static string HeroOf(string slug) => slug.Split('_')[0] switch
    {
        "aeona" or "x" => "Aeona",
        "sylvie" => "Sylvie",
        "vigour" or "healer" or "max" => "Vigour",
        "meiko" or "big" => "Meiko",
        "tank" or "small" => "Helena",
        "dps" => "Rime",
        "medium" => "Gunde",
        _ => "Xavian",
    };

    private static CharacterBuild EveryGear(string hero, Type record) => new()
    {
        Name = "x", Hero = hero, PrimaryStat = 1000, Stamina = 500, Armor = 500, CritRating = 200, HasteRating = 200, SpiritRating = 100,
        Augmentations = [.. Catalog.AllAugmentations.Select(augmentation => new BuildEntry(augmentation.Id, 1, augmentation.Name))],
        Glyphs = [.. Catalog.AllGlyphs.Select(glyph => new BuildEntry(glyph.Id, 1, glyph.Name))],
        Relic1ItemId = Catalog.AllRelicPassives.FirstOrDefault(relic => relic.GetType() == record)?.Items[0].Id ?? AccursedTrophy.RelicItemId,
        WeaponAbilityId = WeaponOf.GetValueOrDefault(record, WeaponAbility.TwilightSkybolt.AbilityId),
    };

    private static MonteCarloResult Sim(Hero hero)
    {
        static double Priority(Ability ability) => ability.Category switch
        {
            AbilityCategory.Spirit => 2000,
            AbilityCategory.Relic => 1000,
            _ => ability.BaseCooldownSeconds,
        };
        var slugs = hero.Abilities.OrderByDescending(Priority).Select(ability => AplNames.Slug(ability.Name)).Distinct();
        var actions = string.Join('\n', slugs.Select((slug, at) => $"actions{(at == 0 ? "" : "+")}=/{slug}"));
        return new MonteCarloSimulator(() => hero, AplParser.ParseScript(actions)).Run(SimTime.FromSeconds(30), 1, 6, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100, HealthFollowsTime = true });
    }

    [Fact]
    public void The_Sweeps_Fight_Casts_Every_Weapon_Ability_And_The_Relic_Powers()
    {
        foreach (var weapon in WeaponOf.Keys)
        {
            var hero = HeroImporter.Import(EveryGear("Xavian", weapon));
            var cast = new HashSet<Type>();
            hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.GetType());
            Sim(hero);
            Assert.Contains(weapon, cast);
            Assert.Superset(new HashSet<Type> { typeof(BloodriteFervor), typeof(ConjurePortal), typeof(MajorInvisibility), typeof(ObsidianSkin), typeof(Rejuvenate),
                typeof(RelicTeleport), typeof(Sanctuary) }, cast);
        }
    }

    public static TheoryData<string, string> GearValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in GearValues) names.Add(value.Record.FullName!, value.Slug);
            return names;
        }
    }

    [Theory]
    [MemberData(nameof(GearValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(GearValues, found => found.Record.FullName == record && found.Slug == slug);
        var raised = 1.5 * value.Defaults[0];
        var line = new EngineOverride(value.Kind, value.Record.Name, slug, value.IsWhole ? Math.Ceiling(raised) : raised);
        Assert.True(value.IsNamedBy(line));
        Assert.True(value.InRange(line.Amount));
        var hero = HeroImporter.Import(EveryGear(HeroOf(slug), value.Record), EngineOverrides.Of([line]));
        Assert.True(hero.Tunings.HasRecord(value.Record));
        var result = Sim(hero);
        Assert.True(double.IsFinite(result.MeanDps) && result.MeanDps > 0);
        Assert.True(result.MeanDtps is not { } taken || double.IsFinite(taken));
    }
}
