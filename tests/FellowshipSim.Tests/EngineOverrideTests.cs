using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Helena.Talents;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Talents;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

public class EngineOverrideTests
{
    private const string FrostBoltActions = "actions=/frost_bolt";

    private static EngineOverride Line(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static CharacterBuild Build(string hero, int[]? talents = null, int[]? legendaries = null, BuildEntry[]? augmentations = null) => new()
    {
        Hero = hero, PrimaryStat = 1000, Stamina = 500, Talents = [.. talents ?? []], LegendaryItemIds = [.. legendaries ?? []],
        Augmentations = [.. augmentations ?? []],
    };

    private static Hero Import(CharacterBuild build, params EngineOverride[] lines) => HeroImporter.Import(build, EngineOverrides.Of(lines));

    private static List<double> Hits(Hero hero, int damageLogId, Action<SimulationContext, EnemyTarget> cast, double seconds)
    {
        var ctx = new SimulationContext(hero);
        var enemy = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 1_000_000_000);
        hero.CurrentTarget = enemy;
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var hits = new List<double>();
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.AbilityId == damageLogId) hits.Add(hit.Amount);
        };
        cast(ctx, enemy);
        ctx.RunUntil(SimTime.FromSeconds(seconds));
        return hits;
    }

    private static void AssertDoubled(List<double> compiled, List<double> doubled)
    {
        Assert.NotEmpty(compiled);
        Assert.Equal(compiled.Count, doubled.Count);
        for (var i = 0; i < compiled.Count; i++) Assert.Equal(2.0, doubled[i] / compiled[i], 9);
    }

    [Fact]
    public void Each_Field_Replaces_The_Abilitys_Base_Value()
    {
        var hero = Import(Build("Rime"), Line("frost_bolt", "coefficient", 2.2), Line("frost_bolt", "cast_time", 1.25),
            Line("frost_bolt", "damage_multiplier", 1.1), Line("bursting_ice", "cooldown", 12.5), Line("bursting_ice", "charges", 3));
        var frostBolt = hero.GetAbility<FrostBolt>()!;
        Assert.Equal(2.2, frostBolt.BaseCoefficient);
        Assert.Equal(1.25, frostBolt.CastTime.TotalSeconds);
        Assert.Equal(1.1, frostBolt.DamageMultiplier);
        frostBolt.AddDamageMultiplier(2.0);
        frostBolt.ResetDamageMultiplier();
        Assert.Equal(1.1, frostBolt.DamageMultiplier);
        var burstingIce = hero.GetAbility<BurstingIce>()!;
        Assert.Equal(12.5, burstingIce.BaseCooldownSeconds);
        Assert.Equal(12.5, burstingIce.Cooldown.TotalSeconds);
        Assert.Equal(3, burstingIce.BaseCharges);
        Assert.Equal(3, burstingIce.MaxCharges);
    }

    [Fact]
    public void An_Override_Keeps_The_Abilitys_Default_Values()
    {
        var hero = Import(Build("Rime"), Line("frost_bolt", "coefficient", 2.2), Line("bursting_ice", "cooldown", 12.5));
        var frostBolt = hero.AbilityOverrides.Single(found => found.Ability is FrostBolt);
        Assert.Equal(2.2, frostBolt.Amounts[AbilityField.Coefficient]);
        Assert.Equal(2.017, frostBolt.Defaults[AbilityField.Coefficient]);
        Assert.Equal(1.5, frostBolt.Defaults[AbilityField.CastTime]);
        Assert.Equal(1.0, frostBolt.Defaults[AbilityField.DamageMultiplier]);
        Assert.False(frostBolt.Defaults.ContainsKey(AbilityField.Cooldown));
        var burstingIce = hero.AbilityOverrides.Single(found => found.Ability is BurstingIce);
        Assert.Equal(10.0, burstingIce.Defaults[AbilityField.Cooldown]);
        Assert.Equal(1.0, burstingIce.Defaults[AbilityField.Charges]);
        Assert.Equal(2, hero.AbilityOverrides.Count);
    }

    [Fact]
    public void Twice_Frost_Bolts_Coefficient_Of_2_017_Doubles_Its_Hit()
    {
        static List<double> Cast(Hero hero)
        {
            var frostBolt = hero.GetAbility<FrostBolt>()!;
            return Hits(hero, frostBolt.DamageLogId, (ctx, enemy) => frostBolt.DealDamage(ctx, enemy), 5);
        }
        AssertDoubled(Cast(Import(Build("Rime"))), Cast(Import(Build("Rime"), Line("frost_bolt", "coefficient", 2 * 2.017))));
    }

    [Fact]
    public void Entropys_Claims_Coefficient_Is_That_Of_Its_Erosion_Ticks()
    {
        static List<double> Cast(Hero hero)
        {
            var claim = hero.GetAbility<EntropysClaim>()!;
            return Hits(hero, claim.Erosion.DamageLogId, claim.Execute, 30);
        }
        var doubled = Import(Build("Aeona"), Line("entropys_claim", "coefficient", 2 * 2.492));
        Assert.Equal(4.984, doubled.GetAbility<EntropysClaim>()!.Erosion.BaseCoefficient);
        AssertDoubled(Cast(Import(Build("Aeona"))), Cast(doubled));
    }

    [Fact]
    public void Chrono_Triggers_Cooldown_Multiplier_Of_0_66667_Is_On_Top_Of_The_Override()
    {
        var hero = Import(Build("Aeona", legendaries: [ChronoTrigger.ChestItemId]), Line("unfolding_doom", "cooldown", 60));
        Assert.Equal(60 * 0.66667, hero.GetAbility<UnfoldingDoom>()!.Cooldown.TotalSeconds, 3);
    }

    [Fact]
    public void Ace_Of_Spades_Adds_Its_Charge_To_The_Override()
    {
        var build = Build("Tariq", [AceOfSpades.TalentId]);
        Assert.Equal(2, Import(build).GetAbility<ChainLightning>()!.MaxCharges);
        var chainLightning = Import(build, Line("chain_lightning", "charges", 3), Line("chain_lightning", "cooldown", 5)).GetAbility<ChainLightning>()!;
        Assert.Equal(4, chainLightning.MaxCharges);
        Assert.Equal(5.0, chainLightning.Cooldown.TotalSeconds);
        Assert.True(chainLightning.ChargesRechargeWithHaste);
        Assert.False(chainLightning.CooldownScalesWithHaste);
    }

    [Fact]
    public void Flower_Power_And_Unrelenting_Thicket_Add_Their_Charge_To_The_Override()
    {
        var hero = Import(Build("Sylvie", [FlowerPower.TalentId], [UnrelentingThicket.HeadItemId]),
            Line("heart_bloom", "charges", 3), Line("heart_bloom", "cooldown", 30), Line("ironleaf_ward", "charges", 2), Line("ironleaf_ward", "cooldown", 40));
        var heartBloom = hero.GetAbility<HeartBloom>()!;
        Assert.Equal(4, heartBloom.MaxCharges);
        Assert.Equal(30.0, heartBloom.Cooldown.TotalSeconds);
        var ironleafWard = hero.GetAbility<IronleafWard>()!;
        Assert.Equal(3, ironleafWard.MaxCharges);
        Assert.Equal(40.0, ironleafWard.Cooldown.TotalSeconds);
    }

    [Fact]
    public void The_Tower_Takes_Its_5_Seconds_Off_After_The_Override_And_The_Multiplier()
    {
        BuildEntry[] tower = [new(TheTower.ProtectiveEnchantId)];
        var alone = Import(Build("Aeona", augmentations: tower), Line("unfolding_doom", "cooldown", 60));
        Assert.Equal(55.0, alone.GetAbility<UnfoldingDoom>()!.Cooldown.TotalSeconds);
        var scaled = Import(Build("Aeona", legendaries: [ChronoTrigger.ChestItemId], augmentations: tower), Line("unfolding_doom", "cooldown", 60));
        Assert.Equal(60 * 0.66667 - 5, scaled.GetAbility<UnfoldingDoom>()!.Cooldown.TotalSeconds, 3);
        var none = Import(Build("Aeona", augmentations: tower), Line("unfolding_doom", "cooldown", 2));
        Assert.Equal(SimTime.Zero, none.GetAbility<UnfoldingDoom>()!.Cooldown);
    }

    [Fact]
    public void Greater_Glacial_Blasts_1_4_Multiplies_The_Damage_Multiplier_Override()
    {
        var hero = Import(Build("Rime", [GreaterGlacialBlast.TalentId]), Line("glacial_blast", "damage_multiplier", 1.5));
        Assert.Equal(1.5 * 1.4, hero.GetAbility<GlacialBlast>()!.DamageMultiplier, 12);
    }

    [Fact]
    public void Alacritous_Healing_Takes_Its_Half_Second_Off_The_Cast_Time_Override()
    {
        var hero = Import(Build("Vigour", [AlacritousHealing.TalentId]), Line("greater_heal", "cast_time", 3));
        Assert.Equal(2.5 / (1.0 + hero.GetHaste(SimTime.Zero)), hero.GetAbility<GreaterHeal>()!.GetAdjustedCastTime().TotalSeconds, 2);
    }

    [Fact]
    public void Earthbournes_Fifth_Is_Of_The_Cooldown_Override()
    {
        var hero = Import(Build("Meiko", [Earthbourne.TalentId]), Line("twin_souls_bulwark", "cooldown", 100));
        var ctx = new SimulationContext(hero);
        ctx.MakeParty([]);
        var enemy = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 1_000_000_000);
        hero.BeginFight(ctx);
        var bulwark = hero.GetAbility<TwinSoulsBulwark>()!;
        bulwark.Execute(ctx, enemy);
        Assert.Equal(100, hero.GetCooldownRemains(bulwark, ctx.CurrentTime), 6);
        hero.GetAbility<ShatterEarth>()!.Execute(ctx, enemy);
        Assert.Equal(80, hero.GetCooldownRemains(bulwark, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Shield_Slam_With_No_Coefficient_Deals_No_Damage()
    {
        var hero = Import(Build("Helena", [GleamingShield.TalentId]), Line("shield_slam", "coefficient", 0));
        var shieldSlam = hero.GetAbility<ShieldSlam>()!;
        Assert.True(shieldSlam.ArmorDamageShare > 0);
        Assert.All(Hits(hero, shieldSlam.DamageLogId, (ctx, enemy) => shieldSlam.DealDamage(ctx, enemy), 5), hit => Assert.Equal(0.0, hit));
    }

    [Fact]
    public void An_Ability_Outside_The_Heros_List_Has_Its_Override()
    {
        var hero = Import(Build("Gunde"), Line("rend", "damage_multiplier", 1.5));
        Assert.Equal(1.5, Assert.Single(hero.AbilityOverrides).Ability.DamageMultiplier);
    }

    [Fact]
    public void The_Last_Entry_Of_A_Value_Applies()
    {
        var overrides = EngineOverrides.Of([Line("frost_bolt", "coefficient", 3), Line("frost_bolt", "cast_time", 1), Line("frostbolt", "coefficient", 4)]);
        Assert.Equal([Line("frost_bolt", "cast_time", 1), Line("frostbolt", "coefficient", 4)], overrides.Entries);
        Assert.Equal(4.0, HeroImporter.Import(Build("Rime"), overrides).GetAbility<FrostBolt>()!.BaseCoefficient);
        Assert.Same(EngineOverrides.None, EngineOverrides.Of([]));
        Assert.Same(EngineOverrides.None, EngineOverrides.Of(null));
    }

    [Theory]
    [InlineData("charges", 0)]
    [InlineData("charges", 2.5)]
    [InlineData("cooldown", -1)]
    [InlineData("cooldown", double.NaN)]
    [InlineData("cooldown", double.PositiveInfinity)]
    [InlineData("speed", 1)]
    public void An_Unknown_Value_Or_One_Out_Of_Range_Leaves_The_Compiled_Value(string value, double amount)
    {
        var hero = Import(Build("Rime"), Line("bursting_ice", value, amount));
        var found = Assert.Single(hero.AbilityOverrides);
        Assert.Empty(found.Amounts);
        Assert.Equal(10.0, found.Ability.Cooldown.TotalSeconds);
        Assert.Equal(1, found.Ability.MaxCharges);
    }

    [Fact]
    public void Each_Field_Has_A_Slug_And_A_Range()
    {
        Assert.Equal(["coefficient", "cast_time", "cooldown", "charges", "damage_multiplier"], AbilityFields.All.Select(AbilityFields.Slug));
        Assert.Equal(Enum.GetValues<AbilityField>(), AbilityFields.All);
        Assert.All(AbilityFields.All, field => Assert.Equal(field, AbilityFields.Find(AbilityFields.Slug(field))));
        Assert.Equal("a whole number from 1 to 10000", AbilityFields.Range(AbilityField.Charges));
        Assert.Equal("a number of at least 0", AbilityFields.Range(AbilityField.Cooldown));
        Assert.True(AbilityFields.InRange(AbilityField.Cooldown, 0));
        Assert.Equal("2.2", AbilityFields.Text(2.2));
        Assert.Equal("3", AbilityFields.Text(3));
    }

    [Fact]
    public void Heroes_Built_At_Once_With_Different_Lists_Keep_Their_Own_Values()
    {
        var heroes = new Hero[200];
        Parallel.For(0, heroes.Length, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
            heroes[i] = i % 2 == 0 ? Import(Build("Rime")) : Import(Build("Rime"), Line("frost_bolt", "coefficient", i)));
        for (var i = 0; i < heroes.Length; i++)
        {
            Assert.Equal(i % 2 == 0 ? 2.017 : i, heroes[i].GetAbility<FrostBolt>()!.BaseCoefficient);
            Assert.Equal(i % 2, heroes[i].AbilityOverrides.Count);
        }
    }

    [Fact]
    public void Every_Worker_Of_A_Sim_Has_The_Overrides()
    {
        static double Dps(int threads, EngineOverrides? overrides) =>
            new MonteCarloSimulator(Build("Rime"), AplParser.ParseScript(FrostBoltActions), overrides)
                .Run(SimTime.FromSeconds(30), 32, degreeOfParallelism: threads).AbilityDpsBreakdown[FrostBolt.AbilityName];
        var doubled = EngineOverrides.Of([Line("frost_bolt", "damage_multiplier", 2)]);
        Assert.Equal(2.0, Dps(8, doubled) / Dps(8, null), 9);
        Assert.Equal(Dps(1, doubled), Dps(8, doubled), 9);
    }

    [Fact]
    public void A_Replays_Hero_Has_No_Overrides()
    {
        var hero = ReplayDriver.CreateHero(new ReplayScript { Character = Build("Rime") });
        Assert.Same(EngineOverrides.None, hero.Overrides);
        Assert.Empty(hero.AbilityOverrides);
    }
}
