using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class SylvieOverrideTests
{
    private const string EveryAbility = """
        actions=/fluttercall_jubilee
        actions+=/hidden_trail
        actions+=/cure_ailment,if=time<3
        actions+=/fluttercall_protect,target_if=first:member.role.tank,if=time>4&time<6
        actions+=/fluttercall_embrace,if=time>20&time<22
        actions+=/ironleaf_ward,target_if=min:member.health.pct
        actions+=/safe_haven
        actions+=/life_petal
        actions+=/heart_bloom
        actions+=/shroomsplosion
        actions+=/fluttercall_heal,target_if=min:member.health.pct,if=!buff.flutterswift.up
        actions+=/prickly_vine
        actions+=/enfeebling_rootsap
        actions+=/fluttercall_restore_life,target_if=min:member.health.pct,if=time>8&time<14
        actions+=/nettlebolt
        """;

    private static readonly PartyMemberSpec[] Others =
    [
        new("Tanky", Role.Tank, "Xavian", 600, 700),
        new("Frosty", Role.Dps, "Rime", 500, 300),
        new("Sparky", Role.Dps, "Ardeos", 500, 300),
    ];

    private static readonly int[] EveryTalent = [.. Sylvie.HeroTalentTree.Select(slot => slot.TalentId)];

    private readonly record struct SylvieFight(SimulationContext Ctx, Sylvie Hero, EnemyTarget Enemy);

    private readonly record struct TimedHeal(int Id, double Raw, PartyMember Member, double Time);

    private static CharacterBuild Build(int[] talents, params int[] legendaries) =>
        new() { Hero = "Sylvie", PrimaryStat = 200, Stamina = 500, Talents = [.. talents], LegendaryItemIds = [.. legendaries] };

    private static SylvieFight Fight(int[] talents, params EngineOverride[] lines) => FightOf(Build(talents), 1, lines);

    private static SylvieFight FightOf(CharacterBuild build, int enemies, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(SylvieValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        var hero = (Sylvie)HeroImporter.Import(build, EngineOverrides.Of(lines));
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty(Others);
        ctx.Outcomes = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes)) { Outcome = new HealOutcome(false, 1.0) };
        for (var i = 1; i <= enemies; i++) ctx.AddEnemy(i, 1, $"Enemy {i}", maxHealth: 100_000_000);
        if (enemies > 0) hero.CurrentTarget = ctx.AllEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        foreach (var member in ctx.Party) member.Health.Lose(member.Health.Max * 0.9, ctx);
        return new SylvieFight(ctx, hero, hero.CurrentTarget);
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfSylvie(string value, double amount) => new(OverrideKind.Hero, "sylvie", value, amount);

    private static EngineOverride[] AbilityLine(string record, string? value, double amount) => value != null ? [Ability(record, value, amount)] : [];

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<TimedHeal> Heals(Sylvie hero)
    {
        var heals = new List<TimedHeal>();
        hero.OnHealingDone += (done, _, member, ctx) =>
            heals.Add(new TimedHeal(((ScriptedHeals)ctx.Outcomes).Requests[^1].AbilityId, done.Raw, member, ctx.CurrentTime.TotalSeconds));
        return heals;
    }

    private static List<double> Hits(Sylvie hero, int logId)
    {
        var hits = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == logId) hits.Add(hit.IsCrit ? hit.Amount / 2 : hit.Amount);
        };
        return hits;
    }

    private static double SecondsOf(SylvieFight fight, AuraDef aura, Actor on) => on.Auras.Get(aura, fight.Ctx.CurrentTime)!.Duration.TotalSeconds;

    private static IEnumerable<TunedValue> SylvieValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Sylvie).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> SylvieValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in SylvieValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Sylvies_1440_Mana_Is_The_Tuned_Start_And_Maximum()
    {
        static void Check(double mana, double most, params EngineOverride[] lines)
        {
            var hero = Fight([], lines).Hero;
            Assert.Equal(mana, hero.ManaHeld);
            Assert.Equal(most, hero.Resources.Get(Sylvie.Mana).Max);
        }
        Check(1440, 1440);
        Check(720, 2880, OfSylvie("mana", 720), OfSylvie("max_mana", 2880));
        Check(1000, 1000, OfSylvie("max_mana", 1000));
    }

    [Theory]
    [InlineData(1, null, 0.0, 7.2)]
    [InlineData(1, "mana_regen_rate", 0.001, 14.4)]
    [InlineData(1, "mana_regen_tick_time", 0.2, 3.6)]
    [InlineData(1, "max_mana", 2880.0, 14.4)]
    [InlineData(0, null, 0.0, 51.84)]
    [InlineData(0, "out_of_combat_mana_regen_rate", 0.0072, 103.68)]
    [InlineData(0, "out_of_combat_mana_regen_tick_time", 0.2, 25.92)]
    public void Sylvies_Mana_A_Second_Changes(int enemies, string? value, double amount, double perSecond)
    {
        var (ctx, hero, _) = FightOf(Build([]), enemies, value != null ? [OfSylvie(value, amount)] : []);
        Assert.Equal(perSecond, hero.ManaRegeneration.PerSecond(ctx), 9);
        hero.Resources.Consume(Sylvie.Mana, 700);
        var held = hero.ManaHeld;
        RunTo(ctx, 6.001);
        Assert.Equal(held + 6.0 * perSecond, hero.ManaHeld, 6);
    }

    [Fact]
    public void Sylvies_1643_Base_Health_And_52_879_A_Stamina_Change_Her_Maximum_Health()
    {
        var plain = Fight([]).Hero.Stats.MaxHealth;
        Assert.Equal(1000.0, Fight([], OfSylvie("base_health", 2643)).Hero.Stats.MaxHealth - plain, 6);
        Assert.Equal(plain - 1643, (Fight([], OfSylvie("stamina_to_max_health_multiplier", 105.758)).Hero.Stats.MaxHealth - 1643) / 2.0, 6);
    }

    [Fact]
    public void Natural_Knowledge_Gives_0_01_Of_The_Tuned_Maximum_Mana()
    {
        static void Check(double gain, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([NaturalKnowledge.TalentId], lines);
            hero.Resources.Consume(Sylvie.Mana, 700);
            var held = hero.ManaHeld;
            hero.Nettlebolt.Execute(ctx, enemy);
            Assert.Equal(gain - 4.0, hero.ManaHeld - held, 6);
        }
        Check(14.4);
        Check(28.8, OfSylvie("max_mana", 2880));
        Check(72.0, Talent("natural_knowledge", "mana_gain_of_max_mana", 0.05));
    }

    [Fact]
    public void Costs_Follow_Each_Abilitys_Cost_And_Embraces_0_8()
    {
        static void Check(double heal, double petal, params EngineOverride[] lines)
        {
            var hero = Fight([], lines).Hero;
            Assert.Equal(heal, hero.FluttercallHeal.ManaCostNow(SimTime.Zero), 9);
            Assert.Equal(petal, hero.LifePetal.ManaCostNow(SimTime.Zero), 9);
        }
        Check(31.2, 63.2);
        Check(80.0, 63.2, Ability("fluttercall_heal", "cost", 100));
        Check(19.5, 39.5, Ability("fluttercall_protect", "embraced_mana_cost", 0.5));
    }

    [Theory]
    [InlineData(null, 4)]
    [InlineData(2, 2)]
    [InlineData(6, 4)]
    [InlineData(0, 0)]
    public void Sylvie_Has_4_Pink_Flutterflies(int? flutterflies, int assigned)
    {
        var (ctx, hero, enemy) = Fight([], flutterflies is { } amount ? [OfSylvie("max_resources_tertiary", amount)] : []);
        foreach (var member in ctx.Party) hero.FluttercallHeal.Assign(ctx, member);
        Assert.Equal(assigned, hero.FluttercallHeal.AssignedCount);
        Assert.Equal(assigned, ctx.Party.Count(member => member.Actor.Auras.HasAura(FluttercallHeal.Assigned, ctx.CurrentTime)));
        hero.RestoreLife.Execute(ctx, enemy);
        RunTo(ctx, 10);
    }

    [Fact]
    public void Synchronized_Fluttering_Sends_4_For_Twice_The_Mana()
    {
        static void Check(int sent, double cost, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([SynchronizedFluttering.TalentId], lines);
            Assert.Equal(cost, hero.FluttercallHeal.ManaCostNow(ctx.CurrentTime), 9);
            hero.FluttercallHeal.Execute(ctx, enemy);
            Assert.Equal(sent, hero.FluttercallHeal.AssignedCount);
        }
        Check(4, 62.4);
        Check(2, 93.6, Talent("synchronized_fluttering", "casted_multi_max_targets", 2), Talent("synchronized_fluttering", "casted_multi_mana_multiplier", 3));
        Check(3, 62.4, OfSylvie("max_resources_tertiary", 3));
    }

    [Theory]
    [InlineData(null, 0.0, 10, 816.75)]
    [InlineData("hot_tick_period", 6.0, 5, 816.75)]
    [InlineData("hot_intellect_coefficient_per_tick", 3.63, 10, 1633.5)]
    public void Fluttercall_Heal_Heals_1_815_Every_3_Seconds(string? value, double amount, int ticks, double heal)
    {
        var (ctx, hero, _) = Fight([], AbilityLine("fluttercall_heal", value, amount));
        var heals = Heals(hero);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        RunTo(ctx, 30.1);
        Assert.Equal(ticks, heals.Count);
        Assert.All(heals, tick => Assert.Equal(heal, tick.Raw, 6));
    }

    [Fact]
    public void Flutterswifts_12_Seconds_And_2_Times_The_Ticks_Follow_The_Tuned_Period()
    {
        static void Check(int ticks, double seconds, params EngineOverride[] lines)
        {
            var fight = Fight([Flutterswift.TalentId], lines);
            var (ctx, hero, _) = fight;
            var heals = Heals(hero);
            hero.Auras.Apply(Flutterswift.Buff, ctx.CurrentTime);
            Assert.Equal(seconds, SecondsOf(fight, Flutterswift.Buff, hero));
            hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
            RunTo(ctx, 18.1);
            Assert.Equal(ticks, heals.Count);
        }
        Check(10, 12.0);
        Check(8, 6.0, Talent("flutterswift", "pink_butterfly_simple_talent_increased_tick_speed_duration", 6));
        Check(14, 12.0, Talent("flutterswift", "pink_butterfly_simple_talent_increased_tick_speed_tick_period_increase", 3));
        Check(5, 12.0, Ability("fluttercall_heal", "hot_tick_period", 6));
    }

    [Fact]
    public void Restore_Lifes_Hot_Is_Trailing_Restorations_15_Seconds_And_9_More_With_The_Talent()
    {
        static void Check(double seconds, int ticks, int[] talents, params EngineOverride[] lines)
        {
            var fight = Fight(talents, lines);
            var (ctx, hero, enemy) = fight;
            var heals = Heals(hero);
            hero.RestoreLife.Execute(ctx, enemy);
            RunTo(ctx, 2.01);
            Assert.Equal(seconds, SecondsOf(fight, FluttercallRestoreLife.Hot, hero));
            RunTo(ctx, 60);
            Assert.Equal(ticks, heals.Count(heal => heal.Id == 1001448));
        }
        const string Base = "pink_butterfly_double_hot_duration";
        const string More = "pink_butterfly_double_talent_increased_hot_duration_additional_seconds";
        Check(15.0, 10, []);
        Check(24.0, 16, [TrailingRestoration.TalentId]);
        Check(30.0, 20, [], Talent("trailing_restoration", Base, 30));
        Check(18.0, 12, [TrailingRestoration.TalentId], Talent("trailing_restoration", More, 3));
        Check(15.0, 5, [], Ability("fluttercall_restore_life", "hot_tick_period", 3));
    }

    [Fact]
    public void Restore_Lifes_Hot_Duration_Is_A_Value_Of_A_Build_Without_Trailing_Restoration()
    {
        var line = Talent("trailing_restoration", "pink_butterfly_double_hot_duration", 30);
        Assert.Null(new OverrideCheck(Build([]), [line]).Problem(line));
    }

    [Fact]
    public void Restore_Life_Lands_After_2_Seconds_For_3_556_And_Beckons_2_Flutterflies()
    {
        static void Check(double seconds, double heal, int left, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            foreach (var member in ctx.Party) hero.FluttercallHeal.Assign(ctx, member);
            var heals = Heals(hero);
            hero.RestoreLife.Execute(ctx, enemy);
            Assert.Equal(left, hero.FluttercallHeal.AssignedCount);
            Assert.Equal(seconds, SecondsOf(fight, FluttercallRestoreLife.Pollinating, hero));
            RunTo(ctx, 10);
            var direct = Assert.Single(heals, found => found.Id == FluttercallRestoreLife.AbilityId);
            Assert.Equal(heal, direct.Raw, 6);
            Assert.Equal(seconds, direct.Time, 3);
        }
        Check(2.0, 1600.2, 2);
        Check(4.0, 900.0, 1, Ability("fluttercall_restore_life", "charge_up_duration", 4), Ability("fluttercall_restore_life", "flash_heal_intellect_coefficient", 2),
            Ability("fluttercall_restore_life", "pink_flutterflies_beckoned", 3));
    }

    [Fact]
    public void Flutterfly_Healing_Is_2_On_The_Protected_Ally_And_1_5_Embraced_And_3_Percent_A_Vine()
    {
        static void Check(double embraced, double shielded, double vine, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([], lines);
            var tank = ctx.Party[1];
            Assert.Equal(embraced, hero.FlutterflyHealing(tank, ctx.CurrentTime), 9);
            hero.PricklyVine.Execute(ctx, enemy);
            Assert.Equal(embraced * vine, hero.FlutterflyHealing(tank, ctx.CurrentTime), 9);
            ctx.BeginCast(hero, hero.Protect, enemy, force: true, member: tank);
            Assert.Equal(shielded * vine, hero.FlutterflyHealing(tank, ctx.CurrentTime), 9);
            Assert.Equal(vine, hero.FlutterflyHealing(ctx.Party[2], ctx.CurrentTime), 9);
        }
        Check(1.5, 2.0, 1.03);
        Check(3.0, 4.0, 1.1, Ability("fluttercall_protect", "embraced_flutterfly_healing", 3), Ability("fluttercall_protect", "protected_flutterfly_healing", 4),
            Ability("prickly_vine", "flutterfly_healing_per_vine", 0.1));
    }

    [Theory]
    [InlineData(null, 0.0, 7, 5.899 * (1 - 0.68 * 2 / 14.0), 2)]
    [InlineData("life_time", 28.0, 14, 5.899 * (1 - 0.68 * 2 / 28.0), 2)]
    [InlineData("life_time", 0.0, 0, 0.0, 2)]
    [InlineData("heal_heal_period", 4.0, 3, 5.899 * (1 - 0.68 * 4 / 14.0), 2)]
    [InlineData("heal_intellect_coefficient", 2.0, 7, 2.0 * (1 - 0.68 * 2 / 14.0), 2)]
    [InlineData("lowest_possible_heal_scale", 1.0, 7, 5.899, 2)]
    [InlineData("boomshrooms", 5.0, 7, 5.899 * (1 - 0.68 * 2 / 14.0), 5)]
    public void Life_Petal_Heals_Every_2_Of_Its_14_Seconds_And_Leaves_2_Boomshrooms(string? value, double amount, int ticks, double first, int boomshrooms)
    {
        var (ctx, hero, enemy) = Fight([], AbilityLine("life_petal", value, amount));
        var heals = Heals(hero);
        hero.LifePetal.Execute(ctx, enemy);
        RunTo(ctx, 35);
        Assert.Equal(ticks, heals.Count);
        if (ticks > 0) Assert.Equal(first * 300, heals[0].Raw, 6);
        Assert.Equal(boomshrooms, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.0, 1.0)]
    public void Life_Petal_Of_0_Seconds_Heals_Its_Lowest_0_32(double lifeTime, double elapsed) =>
        Assert.Equal(0.32, Fight([], Ability("life_petal", "life_time", lifeTime)).Hero.LifePetal.Wane(elapsed), 9);

    [Fact]
    public void Life_Petals_Heal_Wanes_From_0_01_Of_Its_Life()
    {
        Assert.Equal(0.9932, Fight([]).Hero.LifePetal.Wane(0), 9);
        Assert.Equal(0.66, Fight([], Ability("life_petal", "least_elapsed_share", 0.5)).Hero.LifePetal.Wane(0), 9);
        Assert.Equal(0.32, Fight([], Ability("life_petal", "least_elapsed_share", 3)).Hero.LifePetal.Wane(0), 9);
    }

    [Theory]
    [InlineData(null, 0.0, 8, 16.0, 4)]
    [InlineData("duration", 20.0, 10, 20.0, 4)]
    [InlineData("duration", 5.0, 2, 5.0, 4)]
    [InlineData("duration", 0.0, 0, 0.0, 4)]
    [InlineData("period", 4.0, 4, 16.0, 4)]
    [InlineData("amount_of_boomshrooms", 7.0, 8, 16.0, 7)]
    public void Heart_Blooms_Pulses_Are_Its_16_Seconds_Over_2(string? value, double amount, int pulses, double seconds, int boomshrooms)
    {
        var (ctx, hero, enemy) = Fight([], AbilityLine("heart_bloom", value, amount));
        var heals = Heals(hero);
        var withered = -1.0;
        hero.HeartBloom.Withered += c => withered = c.CurrentTime.TotalSeconds;
        hero.RestoreLife.Execute(ctx, enemy);
        hero.HeartBloom.Execute(ctx, enemy);
        if (pulses > 0)
        {
            RunTo(ctx, 2.0);
            Assert.True(hero.HeartBloom.Stored > 0);
        }
        RunTo(ctx, 40);
        Assert.Equal(pulses, heals.Where(heal => heal.Id == HeartBloom.AbilityId).Select(heal => heal.Time).Distinct().Count());
        Assert.Equal(seconds, withered, 3);
        Assert.Equal(boomshrooms, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Fact]
    public void Heart_Bloom_Stores_0_12_And_Flower_Powers_0_08_With_2_Charges()
    {
        static void Check(double share, int charges, int[] talents, params EngineOverride[] lines)
        {
            var hero = Fight(talents, lines).Hero;
            Assert.Equal(share, hero.HeartBloom.StoreScalar);
            Assert.Equal(charges, hero.HeartBloom.MaxCharges);
        }
        Check(0.12, 1, []);
        Check(0.3, 1, [], Ability("heart_bloom", "accumulated_heal_scalar", 0.3));
        Check(0.08, 2, [FlowerPower.TalentId]);
        Check(0.2, 3, [FlowerPower.TalentId], Talent("flower_power", "charges_accumulated_heal_scaler", 0.2), Talent("flower_power", "charges_max_charges", 3));
    }

    [Fact]
    public void In_Bloom_Raises_The_First_4_Pulses_To_1_5()
    {
        static void Check(int pulses, double factor, params EngineOverride[] lines)
        {
            var bloom = Fight([InBloom.TalentId], lines).Hero.HeartBloom;
            Assert.Equal(factor, bloom.PulseFactor(pulses - 1));
            Assert.Equal(1.0, bloom.PulseFactor(pulses));
        }
        Check(4, 1.5);
        Check(6, 3.0, Talent("in_bloom", "increased_early_pulses_number_of_pulses", 6), Talent("in_bloom", "increased_early_pulses_heal_scale", 3));
    }

    [Theory]
    [InlineData(null, 0.0, 10, 1.6, 31.6)]
    [InlineData("vine_seconds", 12.0, 5, 1.6, 16.6)]
    [InlineData("throw_period", 9.0, 4, 1.6, 31.6)]
    [InlineData("first_throw_seconds", 5.0, 10, 5.0, 35.0)]
    [InlineData("wither_seconds", 6.0, 10, 1.6, 35.6)]
    public void Prickly_Vine_Throws_Each_3_Of_Its_27_Seconds_And_Withers_For_2(string? value, double amount, int throws, double first, double gone)
    {
        var (ctx, hero, enemy) = Fight([], AbilityLine("prickly_vine", value, amount));
        var times = new List<double>();
        hero.PricklyVine.Thrown += c => times.Add(c.CurrentTime.TotalSeconds);
        hero.PricklyVine.Execute(ctx, enemy);
        RunTo(ctx, gone - 0.01);
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        RunTo(ctx, gone + 0.01);
        Assert.Equal(0, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(throws, times.Count);
        Assert.Equal(first, times[0], 3);
        RunTo(ctx, gone + 1.6);
        Assert.Equal(1, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Fact]
    public void Prickly_Vines_0_759_Changes_Its_Throw()
    {
        static double Throw(params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([], lines);
            var hits = Hits(hero, LogIds.Effect(PricklyVine.VineEffectId));
            hero.PricklyVine.Execute(ctx, enemy);
            RunTo(ctx, 2);
            return Assert.Single(hits);
        }
        Assert.Equal(1.518 / 0.759, Throw(Ability("prickly_vine", "projectile_turret_damage_intellect_coefficient", 1.518)) / Throw(), 9);
    }

    [Fact]
    public void Enfeebling_Rootsaps_10_Seconds_And_0_8_Change_With_Rowdy_Rootsaps_Debuff()
    {
        static void Check(double seconds, double damage, double speed, params EngineOverride[] lines)
        {
            var fight = Fight([RowdyRootsap.TalentId], lines);
            var (ctx, hero, enemy) = fight;
            hero.PricklyVine.Execute(ctx, enemy);
            hero.GetAbility<EnfeeblingRootsap>()!.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, EnfeeblingRootsap.Debuff, enemy));
            Assert.Equal(seconds, SecondsOf(fight, RowdyRootsap.Debuff, enemy));
            Assert.Equal(damage, enemy.Auras.Fold(StatType.DamageScale, 1.0, ctx.CurrentTime), 9);
            Assert.Equal(speed, enemy.AttackSpeed(ctx.CurrentTime), 9);
            RunTo(ctx, seconds + 1.9);
            Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
            RunTo(ctx, seconds + 2.1);
            Assert.Equal(0, hero.Garden.Vines(ctx.CurrentTime));
        }
        Check(10.0, 0.8, 0.5);
        Check(4.0, 0.3, 0.2, Ability("enfeebling_rootsap", "turret_channel_duration", 4), Ability("enfeebling_rootsap", "debuff_outgoing_damage_scale", 0.3),
            Talent("rowdy_rootsap", "attack_speed_divider", 5));
    }

    [Fact]
    public void Safe_Havens_15_Seconds_And_1_4_Change_With_Dryads_Haven_And_Natural_Protector()
    {
        static void Check(double seconds, double healing, double amount, double shieldSeconds, double scaler, params EngineOverride[] lines)
        {
            var fight = FightOf(Build([NaturalProtector.TalentId], DryadsHaven.LegsItemId), 1, lines);
            var (ctx, hero, enemy) = fight;
            var member = ctx.Party[2];
            hero.SafeHaven.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, SafeHaven.Buff, member.Actor));
            Assert.Equal(seconds, SecondsOf(fight, DryadsHaven.Reduction, member.Actor));
            Assert.Equal(healing, ctx.MemberStat(member, StatType.IncomingHealMultiplier), 9);
            var shield = Assert.Single(member.Absorbs);
            Assert.Equal(amount * hero.PrimaryAttribute(ctx.CurrentTime), shield.Amount, 6);
            Assert.Equal(shieldSeconds, (shield.EndTime - ctx.CurrentTime).TotalSeconds, 6);
            Assert.Equal(scaler, shield.ConsumptionScaler);
            RunTo(ctx, seconds - 0.1);
            Assert.Equal(0, hero.LifePetal.Alive);
            RunTo(ctx, seconds + 0.1);
            Assert.Equal(1, hero.LifePetal.Alive);
        }
        Check(15.0, 1.4, 17.55, 18.0, 0.5);
        Check(5.0, 2.0, 10.0, 30.0, 0.8, Ability("safe_haven", "duration", 5), Ability("safe_haven", "buff_incoming_heal_multiplier", 2),
            Talent("natural_protector", "target_absorb_intellect_coefficient", 10), Talent("natural_protector", "target_absorb_duration", 30),
            Talent("natural_protector", "target_absorb_absorb_damage_mitigation", 0.8));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(5.0, 2)]
    public void Natural_Protector_Shields_A_Member_Once_In_Safe_Havens_15_Seconds(double? duration, int shields)
    {
        var (ctx, hero, enemy) = Fight([NaturalProtector.TalentId], duration is { } amount ? [Ability("safe_haven", "duration", amount)] : []);
        var member = ctx.Party[2];
        var applied = 0;
        hero.OnAbsorbApplied += (_, on, _) => { if (on == member) applied++; };
        hero.SafeHaven.Execute(ctx, enemy);
        RunTo(ctx, 8);
        member.Actor.Auras.Remove(SafeHaven.Buff, ctx.CurrentTime);
        hero.SafeHaven.Execute(ctx, enemy);
        Assert.Equal(shields, applied);
    }

    [Fact]
    public void A_Tuned_Safe_Haven_Is_Still_One_Of_The_Auras_A_Replay_Reads_From_The_Log()
    {
        var (ctx, hero, _) = Fight([], Ability("safe_haven", "duration", 5));
        var member = ctx.Party[2];
        hero.FollowsLog = true;
        Assert.False(hero.ApplyMemberAura(member, SafeHaven.Buff, ctx.CurrentTime));
        Assert.False(hero.ApplyMemberAura(member, DryadsHaven.Reduction, ctx.CurrentTime));
        hero.FollowsLog = false;
        Assert.True(hero.ApplyMemberAura(member, SafeHaven.Buff, ctx.CurrentTime));
        Assert.True(member.Actor.Auras.HasAura(SafeHaven.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Ironleaf_Wards_12_Seconds_And_0_8_And_Blueys_Gambits_0_95_Change()
    {
        static void Check(double seconds, double warded, double gambit, params EngineOverride[] lines)
        {
            var fight = Fight([BlueysGambit.TalentId], lines);
            var (ctx, hero, enemy) = fight;
            var tank = ctx.Party[1];
            var plain = ctx.MemberStat(tank, StatType.IncomingDamageMultiplier);
            ctx.BeginCast(hero, hero.IronleafWard, enemy, force: true, member: tank);
            Assert.Equal(seconds, SecondsOf(fight, IronleafWard.Buff, tank.Actor));
            Assert.Equal(warded, ctx.MemberStat(tank, StatType.IncomingDamageMultiplier) / plain, 9);
            ctx.BeginCast(hero, hero.Protect, enemy, force: true, member: tank);
            Assert.Equal(warded * gambit, ctx.MemberStat(tank, StatType.IncomingDamageMultiplier) / plain, 9);
            var self = ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier);
            hero.Protect.Recall(ctx);
            Assert.Equal(gambit, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier) / self, 9);
        }
        Check(12.0, 0.8, 0.95);
        Check(20.0, 0.5, 0.6, Ability("ironleaf_ward", "duration", 20), Ability("ironleaf_ward", "damage_multiplier_constant", 0.5),
            Talent("blueys_gambit", "damage_taken", 0.6));
    }

    [Theory]
    [InlineData(null, 0.0, 12.0, 8, 6)]
    [InlineData("duration", 6.0, 6.0, 4, 6)]
    [InlineData("duration", 0.0, 0.0, 0, 6)]
    [InlineData("sync_interval", 5.0, 12.0, 2, 6)]
    [InlineData("num_of_turrets", 2.0, 12.0, 8, 2)]
    public void Jubilee_Evens_The_Party_Every_1_5_Of_Its_12_Seconds_And_Spawns_6_Vines(string? value, double amount, double seconds, int evened, int vines)
    {
        var fight = Fight([], [OfSylvie("mana_regen_rate", 0), .. AbilityLine("fluttercall_jubilee", value, amount)]);
        var (ctx, hero, enemy) = fight;
        hero.GainResource(Hero.SpiritPoints, 100, ctx);
        hero.GetAbility<FluttercallJubilee>()!.Execute(ctx, enemy);
        Assert.Equal(vines, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(seconds, SecondsOf(fight, FluttercallJubilee.Buff, ctx.Party[2].Actor));
        var times = 0;
        for (var at = 0.25; at < 20.0; at += 0.5)
        {
            ctx.Party[1].Health.Set(ctx.Party[1].Health.Max, ctx);
            ctx.Party[2].Health.Set(ctx.Party[2].Health.Max * 0.5, ctx);
            RunTo(ctx, at);
            if (Math.Abs(ctx.Party[1].Health.Share - ctx.Party[2].Health.Share) < 0.01) times++;
        }
        Assert.Equal(evened, times);
    }

    [Fact]
    public void Saving_Graces_8_And_30_Seconds_Its_0_5_Threshold_And_2_Times_The_Healing_Change()
    {
        static void Check(double seconds, double exhausted, double factor, params EngineOverride[] lines)
        {
            var fight = Fight([SavingGrace.TalentId], lines);
            var (ctx, hero, _) = fight;
            var member = ctx.Party[2];
            member.Health.Set(member.Health.Max * 0.3, ctx);
            hero.FluttercallHeal.Assign(ctx, member);
            RunTo(ctx, 3.01);
            Assert.Equal(seconds, SecondsOf(fight, SavingGrace.Buff, member.Actor));
            Assert.Equal(exhausted, SecondsOf(fight, SavingGrace.Exhausted, member.Actor));
            Assert.Equal(factor, hero.FluttercallHeal.HealMultipliers[0](member, ctx.CurrentTime));
        }
        Check(8.0, 30.0, 2.0);
        Check(20.0, 60.0, 4.0, Talent("saving_grace", "duration", 20), Talent("saving_grace", "talent_butterfly_heal_low_health_buff_cooldown", 60),
            Talent("saving_grace", "hot_scaler", 4));
        var (ctx, hero, _) = Fight([SavingGrace.TalentId], Talent("saving_grace", "health_percent_to_trigger", 0.1));
        var healthy = ctx.Party[2];
        healthy.Health.Set(healthy.Health.Max * 0.3, ctx);
        hero.FluttercallHeal.Assign(ctx, healthy);
        RunTo(ctx, 3.01);
        Assert.False(healthy.Actor.Auras.HasAura(SavingGrace.Buff, ctx.CurrentTime));
    }

    [Theory]
    [InlineData(null, 0.0, 3, 0.25)]
    [InlineData("additional_projectiles", 5.0, 6, 0.25)]
    [InlineData("additional_projectiles", 0.0, 1, 0.25)]
    [InlineData("ppm", 4.0, 3, 0.5)]
    public void Sprouting_Nettles_Throws_2_More_Bolts_At_2_Procs_A_Minute(string? value, double amount, int bolts, double chance)
    {
        var (ctx, hero, enemy) = Fight([SproutingNettles.TalentId], value != null ? [Talent("sprouting_nettles", value, amount)] : []);
        var rolls = new ForcedProcs(ctx.Outcomes, _ => true);
        ctx.Outcomes = rolls;
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        RunTo(ctx, 3.01);
        Assert.Equal(chance, rolls.ChancesOf(SproutingNettles.ProcKey)[0], 9);
        Assert.True(hero.Auras.HasAura(SproutingNettles.Buff, ctx.CurrentTime));
        var hits = Hits(hero, Nettlebolt.AbilityId);
        hero.Nettlebolt.Execute(ctx, enemy);
        RunTo(ctx, 4);
        Assert.Equal(bolts, hits.Count);
    }

    [Fact]
    public void Nettlebolts_1_5_And_3_Seconds_Come_Off_Life_Petal()
    {
        static void Check(double seconds, double critSeconds, params EngineOverride[] lines)
        {
            foreach (var crit in new[] { false, true })
            {
                var (ctx, hero, enemy) = Fight([], lines);
                hero.Nettlebolt.CritChanceBonus = crit ? 1.0 : -1.0;
                hero.LifePetal.Execute(ctx, enemy);
                hero.LifePetal.Execute(ctx, enemy);
                hero.Nettlebolt.Execute(ctx, enemy);
                Assert.Equal(60.0 - (crit ? critSeconds : seconds), hero.GetCooldownRemains(hero.LifePetal, ctx.CurrentTime), 6);
            }
        }
        Check(1.5, 3.0);
        Check(5.0, 9.0, Ability("nettlebolt", "petal_germination_seconds", 5), Ability("nettlebolt", "petal_germination_crit_seconds", 9));
    }

    [Fact]
    public void Nurtured_Havens_1_2_And_3_Seconds_Come_Off_Safe_Haven()
    {
        static void Check(double vine, double petal, double bloom, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([NurturedHaven.TalentId], lines);
            hero.SafeHaven.Execute(ctx, enemy);
            hero.LifePetal.Execute(ctx, enemy);
            hero.HeartBloom.Execute(ctx, enemy);
            hero.PricklyVine.Execute(ctx, enemy);
            RunTo(ctx, 15);
            Assert.Equal(120 - 15 - petal, hero.GetCooldownRemains(hero.SafeHaven, ctx.CurrentTime), 6);
            RunTo(ctx, 20);
            Assert.Equal(120 - 20 - petal - bloom, hero.GetCooldownRemains(hero.SafeHaven, ctx.CurrentTime), 6);
            RunTo(ctx, 40);
            Assert.Equal(120 - 40 - petal - bloom - vine, hero.GetCooldownRemains(hero.SafeHaven, ctx.CurrentTime), 6);
        }
        Check(1, 2, 3);
        Check(5, 6, 7, Talent("nurtured_haven", "reduced_cooldown_despawn_projectile_turret_reduction_in_seconds", 5),
            Talent("nurtured_haven", "reduced_cooldown_despawn_healing_aoe_totem_reduction_in_seconds", 6),
            Talent("nurtured_haven", "reduced_cooldown_despawn_durational_aoe_heal_placement_reduction_in_seconds", 7));
    }

    [Fact]
    public void Symbiosis_Shimmering_Wings_Verdant_Restoration_And_Every_Other_Flutter_Change()
    {
        static void Check(double vine, double extra, double wings, double crit, double cost, double seconds, params EngineOverride[] lines)
        {
            var fight = Fight([Symbiosis.TalentId, ShimmeringWings.TalentId, VerdantRestoration.TalentId, EveryOtherFlutter.TalentId], lines);
            var (ctx, hero, enemy) = fight;
            var heals = Heals(hero);
            Assert.Equal(crit, hero.RestoreLife.DirectCritChance);
            hero.LifePetal.Execute(ctx, enemy);
            hero.PricklyVine.Execute(ctx, enemy);
            RunTo(ctx, 1.7);
            Assert.Equal(extra * 5.899 * 300 * (1 - 0.68 * 1.6 / 14.0), Assert.Single(heals).Raw, 6);
            hero.RestoreLife.Execute(ctx, enemy);
            RunTo(ctx, 4);
            hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
            hero.FluttercallHeal.Assign(ctx, ctx.HeroMember);
            Assert.Equal(1.0 + 2 * vine, hero.PricklyVine.ThrowMultipliers[0](ctx), 9);
            Assert.Equal(wings, hero.FluttercallHeal.HealMultipliers[0](ctx.HeroMember, ctx.CurrentTime));
            Assert.Equal(1.0, hero.FluttercallHeal.HealMultipliers[0](ctx.Party[1], ctx.CurrentTime));
            hero.Auras.Apply(EveryOtherFlutter.Buff, ctx.CurrentTime);
            Assert.Equal(seconds, SecondsOf(fight, EveryOtherFlutter.Buff, hero));
            Assert.Equal(cost, hero.RestoreLife.ManaCostNow(ctx.CurrentTime), 9);
        }
        Check(0.12, 0.25, 1.25, 0.5, 36.6, 8.0);
        Check(0.5, 1.0, 2.0, 0.9, 24.4, 20.0, Talent("symbiosis", "damage_increase_per_pink_butterfly_damage_increase", 0.5), Talent("symbiosis", "extra_tick_power", 1),
            Talent("shimmering_wings", "increase_healing_to_simple_pink_flutterfly_heal_scaler", 2),
            Talent("verdant_restoration", "pink_butterfly_double_talent_increased_critical_strike_chance", 0.9),
            Talent("every_other_flutter", "pink_butterfly_double_talent_mana_cost_reduce_buff_on_other_ability_commit_mana_cost_scaler", 0.5),
            Talent("every_other_flutter", "mana_cost_reduce_buff_on_other_ability_commit_buff_duration", 20));
    }

    [Fact]
    public void Boomshrooms_Mature_After_Half_Of_3_Seconds_And_Bloomin_Heals_For_5_Of_Them()
    {
        static void Check(double grown, int healing, double heal, double last, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([BloominBoomshrooms.TalentId], lines);
            hero.Shroomsplosion.Bud(ctx, 7);
            RunTo(ctx, grown - 0.01);
            Assert.Equal(0, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
            RunTo(ctx, grown + 0.01);
            Assert.Equal(7, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
            var heals = Heals(hero);
            var struck = 0.0;
            hero.Shroomsplosion.Exploded += (c, _) => struck = c.CurrentTime.TotalSeconds;
            hero.Shroomsplosion.Execute(ctx, enemy);
            RunTo(ctx, grown + 5);
            Assert.Equal(healing, heals.Count);
            Assert.All(heals, found => Assert.Equal(heal * 300, found.Raw, 6));
            Assert.Equal(last, struck - grown - 0.01, 3);
        }
        Check(1.5, 5, 2.31, 0.6);
        Check(6.0, 2, 1.0, 0.3, Ability("shroomsplosion", "growth_duration", 6), Ability("shroomsplosion", "growth_scale", 1),
            Ability("shroomsplosion", "send_out_delay_between_minion", 0.05), Talent("bloomin_boomshrooms", "ally_target_heal_max_num_of_minions_to_ally", 2),
            Talent("bloomin_boomshrooms", "ally_target_heal_heal_intellect_coefficient", 1));
    }

    [Theory]
    [InlineData(null, 60.0)]
    [InlineData(10.0, 10.0)]
    public void Boomshrooms_Live_60_Seconds(double? life, double seconds)
    {
        var (ctx, hero, _) = Fight([], life is { } amount ? [Ability("shroomsplosion", "life_time", amount)] : []);
        hero.Shroomsplosion.Bud(ctx, 3);
        RunTo(ctx, seconds - 0.1);
        Assert.Equal(3, hero.Auras.GetStacks(Shroomsplosion.Mature, ctx.CurrentTime));
        RunTo(ctx, seconds + 0.1);
        Assert.Equal(0, hero.Auras.GetStacks(Shroomsplosion.Mature, ctx.CurrentTime));
    }

    [Theory]
    [InlineData(null, 6.0)]
    [InlineData(20.0, 20.0)]
    [InlineData(0.0, 0.0)]
    public void Hidden_Trail_Lasts_6_Seconds(double? duration, double seconds)
    {
        var fight = Fight([], duration is { } amount ? [Ability("hidden_trail", "buff_duration", amount)] : []);
        fight.Hero.GetAbility<HiddenTrail>()!.Execute(fight.Ctx, fight.Enemy);
        Assert.Equal(seconds, SecondsOf(fight, HiddenTrail.Buff, fight.Hero));
        RunTo(fight.Ctx, seconds + 0.1);
        Assert.False(fight.Hero.Auras.HasAura(HiddenTrail.Buff, fight.Ctx.CurrentTime));
    }

    [Fact]
    public void The_Dragons_0_1_Of_Maximum_Health_Has_No_Tuned_Value()
    {
        Assert.Equal(0.1, Fight([]).Hero.PerkRow!.DragonMaxHealthShare);
        Assert.DoesNotContain(SylvieValues, value => value.Slug.Contains("dragon", StringComparison.Ordinal));
    }

    private static MonteCarloResult Sim(Hero hero, int enemies) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100, Party = Others });

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void The_Sweeps_Fight_Casts_Every_Ability_Of_Sylvie(int enemies)
    {
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.None);
        var cast = new HashSet<string>();
        var healed = new HashSet<string>();
        var dealt = new HashSet<int>();
        hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.Name);
        hero.OnHealingDone += (_, ability, _, _) => { if (ability != null) healed.Add(ability.Name); };
        hero.OnDamageDealt += (in hit) => dealt.Add(hit.AbilityId);
        Sim(hero, enemies);
        Assert.Empty(hero.Abilities.OfType<SylvieAbility>().Select(ability => ability.Name).Except(cast));
        Assert.Superset(new HashSet<string> { "Fluttercall: Heal", "Fluttercall: Restore Life", "Heart Bloom", "Life Petal", "Shroomsplosion" }, healed);
        Assert.Superset(new HashSet<int> { 1076, 1001440, 1001474 }, dealt);
    }

    [Theory]
    [MemberData(nameof(SylvieValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(SylvieValues, found => found.Record.Name == record && found.Slug == slug);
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
            Assert.True(double.IsFinite(result.MeanHps!.Value) && result.MeanHps > 0);
        }
    }
}
