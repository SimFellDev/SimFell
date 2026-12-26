using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class VigourOverrideTests
{
    private const string EveryAbility = """
        actions=/avatar_of_light
        actions+=/levitate,if=time>12
        actions+=/lightshapers_ward
        actions+=/runic_proliferation
        actions+=/remove_magic,if=time<6
        actions+=/dawnflare,if=time>8&time<14
        actions+=/dawnbreaker_orb,if=time>3
        actions+=/soulbrand,if=!dot.soulbrand.ticking&runes>=2
        actions+=/rune_of_renewal,target_if=min:member.health.pct+100*member.buff.rune_of_renewal.up,if=!member.buff.rune_of_renewal.up
        actions+=/luminous_barrier,target_if=min:member.health.pct
        actions+=/circle_of_light
        actions+=/radiant_blast
        actions+=/greater_heal,if=time>20&time<24
        actions+=/rune_of_renewal,if=runes>=4
        """;

    private static readonly PartyMemberSpec[] Others =
    [
        new("Tanky", Role.Tank, "Helena", 600, 700),
        new("Frosty", Role.Dps, "Rime", 500, 300),
        new("Sparky", Role.Dps, "Ardeos", 500, 300),
    ];

    private static readonly int[] EveryTalent = [.. Vigour.HeroTalentTree.Select(slot => slot.TalentId)];

    private readonly record struct VigourFight(SimulationContext Ctx, Vigour Hero, EnemyTarget Enemy);

    private static CharacterBuild Build(params int[] talents) => new() { Hero = "Vigour", PrimaryStat = 200, Stamina = 500, Talents = [.. talents] };

    private static VigourFight Fight(int[] talents, params EngineOverride[] lines) => FightOf(talents, 1, lines);

    private static VigourFight FightOf(int[] talents, int enemies, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(VigourValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        var hero = (Vigour)HeroImporter.Import(Build(talents), EngineOverrides.Of(lines));
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty(Others);
        ctx.Outcomes = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes)) { Outcome = new HealOutcome(false, 1.0) };
        for (var i = 1; i <= enemies; i++) ctx.AddEnemy(i, 1, $"Enemy {i}", maxHealth: 100_000_000);
        if (enemies > 0) hero.CurrentTarget = ctx.AllEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        foreach (var member in ctx.Party) member.Health.Lose(member.Health.Max * 0.9, ctx);
        return new VigourFight(ctx, hero, hero.CurrentTarget);
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfVigour(string value, double amount) => new(OverrideKind.Hero, "vigour", value, amount);

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<double> Hits(Vigour hero, int logId)
    {
        var hits = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == logId) hits.Add(hit.IsCrit ? hit.Amount / 2 : hit.Amount);
        };
        return hits;
    }

    private static List<RecordedHeal> Heals(Vigour hero, int logId)
    {
        var heals = new List<RecordedHeal>();
        hero.OnHealingDone += (done, _, member, ctx) =>
        {
            var id = ((ScriptedHeals)ctx.Outcomes).Requests[^1].AbilityId;
            if (id == logId) heals.Add(new RecordedHeal(id, done.Raw, member, ctx.CurrentTime.TotalSeconds));
        };
        return heals;
    }

    private static double Int(Vigour hero) => hero.PrimaryAttribute(SimTime.Zero);

    private static double SecondsOf(VigourFight fight, AuraDef aura, Actor on) => on.Auras.Get(aura, fight.Ctx.CurrentTime)!.Duration.TotalSeconds;

    private static IEnumerable<TunedValue> VigourValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Vigour).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> VigourValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in VigourValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Vigours_1440_Mana_And_3_Of_6_Runes_Are_The_Tuned_Start_And_Maximum()
    {
        static void Check(double mana, double mostMana, double runes, double mostRunes, params EngineOverride[] lines)
        {
            var hero = Fight([], lines).Hero;
            Assert.Equal(mana, hero.ManaHeld);
            Assert.Equal(mostMana, hero.ManaMax);
            Assert.Equal(runes, hero.RunesHeld);
            Assert.Equal(mostRunes, hero.Resources.Get(Vigour.RadiantRunes).Max);
        }
        Check(1440, 1440, 3, 6);
        Check(720, 2880, 5, 10, OfVigour("mana", 720), OfVigour("max_mana", 2880), OfVigour("resources", 5), OfVigour("max_resources", 10));
        Check(1000, 1000, 2, 2, OfVigour("max_mana", 1000), OfVigour("max_resources", 2));
    }

    [Theory]
    [InlineData(1, null, 0.0, 7.2)]
    [InlineData(1, "mana_regen_rate", 0.001, 14.4)]
    [InlineData(1, "mana_regen_tick_time", 0.2, 3.6)]
    [InlineData(1, "max_mana", 2880.0, 14.4)]
    [InlineData(0, null, 0.0, 51.84)]
    [InlineData(0, "out_of_combat_mana_regen_rate", 0.0072, 103.68)]
    [InlineData(0, "out_of_combat_mana_regen_tick_time", 0.2, 25.92)]
    public void Vigours_Mana_A_Second_Changes(int enemies, string? value, double amount, double perSecond)
    {
        var (ctx, hero, _) = FightOf([], enemies, value != null ? [OfVigour(value, amount)] : []);
        Assert.Equal(perSecond, hero.ManaRegeneration.PerSecond(ctx), 9);
        hero.SpendMana(700, ctx);
        var held = hero.ManaHeld;
        RunTo(ctx, 6.001);
        Assert.Equal(held + 6.0 * perSecond, hero.ManaHeld, 6);
    }

    [Fact]
    public void Vigours_1692_Health_And_52_158_A_Stamina_Change_His_Health_And_The_Orbs_Scale()
    {
        static void Check(double health, double perStamina, params EngineOverride[] lines)
        {
            var (ctx, hero, _) = Fight([], lines);
            Assert.Equal(health, hero.Stats.BaseHealth);
            Assert.Equal(perStamina, hero.Stats.StaminaToMaxHealth);
            Assert.Equal(1.0, hero.DawnbreakerOrb.HealScale(ctx.HeroMember));
            var tank = ctx.Party[1];
            Assert.Equal(Math.Clamp(tank.Record.StaminaToMaxHealthMultiplier / perStamina, 0.5, 2.0), hero.DawnbreakerOrb.HealScale(tank), 9);
        }
        Check(1692, 52.158);
        Check(3000, 80, OfVigour("base_health", 3000), OfVigour("stamina_to_max_health_multiplier", 80));
        Check(1692, 0, OfVigour("stamina_to_max_health_multiplier", 0));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(2.5, 2.5)]
    public void A_Spirit_Refund_Gives_1_Rune(double? runes, double gained)
    {
        var (ctx, hero, _) = Fight([], runes is { } amount ? [OfVigour("spirit_refund_runes", amount)] : []);
        var held = hero.RunesHeld;
        hero.GuaranteedSpiritRefunds.Add(_ => true);
        hero.SpendMana(1, ctx);
        Assert.Equal(held + gained, hero.RunesHeld, 9);
    }

    [Theory]
    [InlineData(null, 0.0, 2.0, 1.0, 4, 0.6)]
    [InlineData("charge_up_multiple_cost", 3.0, 3.0, 1.0, 4, 0.6)]
    [InlineData("resource_fraction_cost", 2.0, 2.0, 2.0, 4, 0.6)]
    [InlineData("charge_up_multiple_damage_multiplier", 0.9, 2.0, 1.0, 4, 0.9)]
    [InlineData("targets", 2.0, 2.0, 1.0, 2, 0.6)]
    public void A_Held_Barrier_Costs_2_Runes_And_Shields_4_Members_At_0_6(string? value, double amount, double held, double tapped, int members, double power)
    {
        var record = value == "targets" ? "grand_design" : "luminous_barrier";
        var (ctx, hero, enemy) = Fight([], value != null ? [Ability(record, value, amount)] : []);
        var barrier = hero.LuminousBarrier;
        Assert.Equal(tapped, barrier.RuneCostNow(ctx));
        barrier.Held = true;
        Assert.Equal(held, barrier.RuneCostNow(ctx));
        barrier.Execute(ctx, enemy);
        Assert.Equal(3 - held, hero.RunesHeld, 9);
        var shielded = ctx.Party.Where(member => member.AbsorbAmount(ctx.CurrentTime) > 0).ToList();
        Assert.Equal(members, shielded.Count);
        Assert.All(shielded, member => Assert.Equal(12.128 * Int(hero) * power, member.AbsorbAmount(ctx.CurrentTime), 6));
    }

    [Fact]
    public void Each_Rune_Ability_Reads_Its_Own_Costs_And_Powers()
    {
        var (ctx, hero, _) = Fight([], Ability("rune_of_renewal", "resource_fraction_cost", 2), Ability("soulbrand", "charge_up_multiple_cost", 3));
        RuneAbility[] runes = [hero.RuneOfRenewal, hero.LuminousBarrier, hero.Soulbrand];
        Assert.Equal([2, 1, 1], runes.Select(ability => ability.RuneCostNow(ctx)));
        foreach (var ability in runes) ability.Held = true;
        Assert.Equal([2, 2, 3], runes.Select(ability => ability.RuneCostNow(ctx)));
    }

    [Fact]
    public void Runic_Proliferations_8_Seconds_3_Runes_And_1_2_Power_Change()
    {
        static void Check(double seconds, double runes, double rune, double barrier, params EngineOverride[] lines)
        {
            var fight = Fight([], [OfVigour("resources", 1), .. lines]);
            var (ctx, hero, enemy) = fight;
            hero.RunicProliferation.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, RunicProliferation.Buff, hero));
            Assert.Equal(1 + runes, hero.RunesHeld, 9);
            var heals = Heals(hero, RuneOfRenewal.AbilityId);
            hero.RuneOfRenewal.Execute(ctx, enemy);
            Assert.Equal(8.971 * Int(hero) * rune, Assert.Single(heals).Raw, 6);
            hero.LuminousBarrier.Execute(ctx, enemy);
            Assert.Equal(12.128 * Int(hero) * barrier, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        }
        Check(8, 3, 1.2, 1.2);
        Check(20, 4, 2, 2, Ability("runic_proliferation", "gmmc_vigor_instant_resource_gain_buff_duration_c", 20),
            Ability("runic_proliferation", "resource_gain", 4), Ability("rune_of_renewal", "instant_resource_gain_buff_rune_ability_enhancement_multiplier", 2));
        Check(8, 3, 1.2, 1.2, Ability("soulbrand", "instant_resource_gain_buff_rune_ability_enhancement_multiplier", 2));
    }

    [Fact]
    public void Avatar_Of_Lights_9_Seconds_4_22_Half_Mana_And_1_5_Damage_Change()
    {
        static void Check(double seconds, double coefficient, double cost, double damage, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            var hits = Hits(hero, RadiantBlast.AbilityId);
            hero.RadiantBlast.Execute(ctx, enemy);
            var heals = Heals(hero, AvatarOfLight.AbilityId);
            hero.GainResource(Hero.SpiritPoints, 100, ctx);
            hero.AvatarOfLight.Execute(ctx, enemy);
            Assert.Equal(4, heals.Count);
            Assert.All(heals, heal => Assert.Equal(coefficient * Int(hero), heal.Raw, 6));
            Assert.Equal(seconds, SecondsOf(fight, AvatarOfLight.Buff, hero));
            Assert.Equal(88 * cost, hero.GreaterHeal.ManaCostNow(ctx), 9);
            Assert.Equal(118 * cost, hero.CircleOfLight.ManaCostNow(ctx), 9);
            hero.RadiantBlast.Execute(ctx, enemy);
            Assert.Equal(damage, hits[1] / hits[0], 6);
        }
        Check(9, 4.22, 0.5, 1.5);
        Check(20, 8, 0.25, 3, Ability("avatar_of_light", "self_buff_duration", 20), Ability("avatar_of_light", "heal_intellect_coefficient", 8),
            Ability("avatar_of_light", "heal_cost_multiplier", 0.25), Ability("avatar_of_light", "damage_multiplier_constant", 3));
    }

    [Theory]
    [InlineData(null, 5.0)]
    [InlineData(12.0, 12.0)]
    [InlineData(0.0, 0.0)]
    public void Ascending_Avatar_Gives_5_Seconds_Of_Avatar_Of_Light(double? seconds, double held)
    {
        var (ctx, hero, enemy) = Fight([AscendingAvatar.TalentId], seconds is { } amount ? [Talent("ascending_avatar", "charged_movement_speed_self_buff_duration", amount)] : []);
        RunTo(ctx, 1);
        hero.Levitate.Execute(ctx, enemy);
        Assert.Equal(held, hero.Auras.Get(AvatarOfLight.Buff, ctx.CurrentTime)?.Duration.TotalSeconds ?? 0.0);
    }

    [Fact]
    public void Levitates_And_Wards_Seconds_Avoidance_And_Damage_Change()
    {
        static void Check(double levitate, double avoidance, double ward, double taken, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            hero.Levitate.Execute(ctx, enemy);
            hero.Abilities.OfType<LightshapersWard>().Single().Execute(ctx, enemy);
            Assert.Equal(levitate, SecondsOf(fight, Levitate.Buff, hero));
            Assert.Equal(avoidance, ctx.MemberStat(ctx.HeroMember, StatType.Avoidance), 9);
            Assert.Equal(ward, SecondsOf(fight, LightshapersWard.Buff, hero));
            Assert.Equal(taken, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        }
        Check(5, 0.4, 12, 0.8);
        Check(8, 0.1, 30, 0.5, Ability("levitate", "duration", 8), Ability("levitate", "avoidance_increase", 0.1),
            Ability("lightshapers_ward", "duration", 30), Ability("lightshapers_ward", "reduced_incoming_damage_scale", 0.5));
    }

    [Fact]
    public void Luminous_Barriers_12_Seconds_0_5_And_Its_Residual_15_Seconds_And_0_95_Change()
    {
        static void Check(double seconds, double scaler, double coefficient, double residual, double taken, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            hero.LuminousBarrier.Execute(ctx, enemy);
            var absorb = Assert.Single(ctx.HeroMember.Absorbs);
            Assert.Equal(seconds, absorb.EndTime.TotalSeconds, 9);
            Assert.Equal(scaler, absorb.ConsumptionScaler);
            Assert.Equal(coefficient * Int(hero), absorb.Amount, 6);
            RunTo(ctx, seconds + 0.01);
            Assert.Equal(residual, SecondsOf(fight, LuminousBarrier.Residual, hero));
            Assert.Equal(taken, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        }
        Check(12, 0.5, 12.128, 15, 0.95);
        Check(20, 0.8, 6, 4, 0.5, Ability("luminous_barrier", "duration", 20), Ability("luminous_barrier", "consumption_scaler", 0.8),
            Ability("luminous_barrier", "absorb_intellect_coefficient", 6), Ability("luminous_barrier", "residual_seconds", 4),
            Ability("luminous_barrier", "residual_damage_taken", 0.5));
    }

    [Theory]
    [InlineData(null, null, 1, 2)]
    [InlineData(3, null, 3, 2)]
    [InlineData(null, 4, 1, 4)]
    [InlineData(2, 3, 2, 3)]
    public void Luminous_Barriers_1_Charge_Is_2_With_Sacred_Barrier(int? baseline, int? most, int charges, int withTalent)
    {
        List<EngineOverride> lines = [];
        if (baseline is { } count) lines.Add(Ability("luminous_barrier", "baseline_charge_count", count));
        Assert.Equal(charges, Fight([], [.. lines]).Hero.LuminousBarrier.MaxCharges);
        if (most is { } raised) lines.Add(Talent("sacred_barrier", "single_target_absorb_talent_single_target_absorb_charges_max_charges", raised));
        Assert.Equal(withTalent, Fight([SacredBarrier.TalentId], [.. lines]).Hero.LuminousBarrier.MaxCharges);
    }

    [Theory]
    [InlineData(null, 0.0, 30.0, 0.35, 16.0)]
    [InlineData("gmmc_vigor_single_target_charged_hot_duration_c", 50.0, 50.0, 0.35, 16.0)]
    [InlineData("echo_share", 0.7, 30.0, 0.7, 16.0)]
    [InlineData("echo_rune_intellect_coefficient", 32.0, 30.0, 0.35, 32.0)]
    public void Rune_Of_Renewal_Echoes_0_35_For_30_Seconds(string? value, double amount, double seconds, double share, double perRune)
    {
        var fight = Fight([], value != null ? [Ability("rune_of_renewal", value, amount)] : []);
        var (ctx, hero, enemy) = fight;
        hero.RuneOfRenewal.Execute(ctx, enemy);
        Assert.Equal(seconds, SecondsOf(fight, hero.RuneOfRenewal.Buff, hero));
        Assert.Equal(seconds, hero.RuneOfRenewal.RuneRemains(ctx.HeroMember, ctx.CurrentTime), 9);
        RunTo(ctx, 0.01);
        var echoes = Heals(hero, RuneOfRenewal.EchoLogId);
        var held = hero.RunesHeld;
        hero.GreaterHeal.Execute(ctx, enemy);
        RunTo(ctx, 0.02);
        var echo = Assert.Single(echoes).Raw;
        Assert.Equal(16.524 * Int(hero) * share, echo, 6);
        var now = ctx.CurrentTime;
        var stats = 1.0 + hero.CritChance(now) + hero.GetHaste(now) + hero.Expertise(now) + hero.SpiritPercent(now);
        Assert.Equal(echo / (perRune * Int(hero) * stats), hero.RunesHeld - held, 9);
    }

    [Fact]
    public void A_Rune_And_A_Brand_Of_0_Seconds_Leave_No_Aura()
    {
        var (ctx, hero, enemy) = Fight([], Ability("rune_of_renewal", "gmmc_vigor_single_target_charged_hot_duration_c", 0), Ability("soulbrand", "duration", 0));
        RunTo(ctx, 1);
        var ticks = Hits(hero, Soulbrand.DotLogId);
        hero.RuneOfRenewal.Execute(ctx, enemy);
        hero.Soulbrand.Execute(ctx, enemy);
        Assert.False(hero.RuneOfRenewal.HasRune(ctx.HeroMember, ctx.CurrentTime));
        Assert.False(hero.Auras.HasAura(hero.RuneOfRenewal.Buff, ctx.CurrentTime));
        Assert.False(hero.Soulbrand.Brands(enemy));
        Assert.False(enemy.Auras.HasAura(Soulbrand.Debuff, ctx.CurrentTime));
        RunTo(ctx, 10);
        Assert.Empty(ticks);
    }

    [Theory]
    [InlineData(null, 0.0, 24.0, 8, 3, 3.019, 0.0375, 1.8)]
    [InlineData("duration", 48.0, 48.0, 16, 3, 3.019, 0.0375, 1.8)]
    [InlineData("period", 6.0, 24.0, 4, 3, 3.019, 0.0375, 1.8)]
    [InlineData("buff_active_additional_direct_damage_number_of_ticks", 5.0, 24.0, 8, 5, 3.019, 0.0375, 1.8)]
    [InlineData("intellect_damage_coefficient", 6.0, 24.0, 8, 3, 6.0, 0.0375, 1.8)]
    [InlineData("resource_fraction_gain_per_tick", 0.1, 24.0, 8, 3, 3.019, 0.1, 1.8)]
    [InlineData("mana_gain_per_tick", 0.005, 24.0, 8, 3, 3.019, 0.0375, 7.2)]
    [InlineData("max_mana", 2880.0, 24.0, 8, 3, 3.019, 0.0375, 3.6)]
    public void Soulbrand_Ticks_Each_3_Of_Its_24_Seconds_And_Gives_Runes_And_Mana(string? value, double amount, double seconds, int ticks, int remnantTicks,
        double coefficient, double runes, double mana)
    {
        EngineOverride[] lines = value switch
        {
            null => [],
            "max_mana" => [OfVigour(value, amount)],
            _ => [Ability("soulbrand", value, amount)],
        };
        var fight = Fight([], [OfVigour("mana_regen_rate", 0), .. lines]);
        var (ctx, hero, enemy) = fight;
        hero.SpendMana(500, ctx);
        var heldMana = hero.ManaHeld;
        var remnants = Hits(hero, Soulbrand.RemnantLogId);
        var hits = Hits(hero, Soulbrand.DotLogId);
        hero.Soulbrand.Execute(ctx, enemy);
        var heldRunes = hero.RunesHeld;
        Assert.Equal(seconds, SecondsOf(fight, Soulbrand.Debuff, enemy));
        RunTo(ctx, seconds + 1);
        Assert.Equal(ticks, hits.Count);
        Assert.All(hits, hit => Assert.Equal(hits[0], hit, 6));
        Assert.Equal(remnantTicks, Assert.Single(remnants) / hits[0], 6);
        Assert.Equal(coefficient * Int(hero) * 1.0, hits[0] / hero.DamageMultiplierAgainst(enemy, SimTime.Zero), 6);
        Assert.Equal(ticks * runes, hero.RunesHeld - heldRunes, 6);
        Assert.Equal(ticks * mana, hero.ManaHeld - heldMana, 6);
    }

    [Theory]
    [InlineData(null, 0.0, 5.0, 50, 2.0)]
    [InlineData("orb_lifetime", 8.0, 8.0, 80, 2.0)]
    [InlineData("touch_seconds", 0.25, 5.0, 20, 2.0)]
    [InlineData("resource_cost", 1.0, 5.0, 50, 1.0)]
    public void Dawnbreaker_Orb_Touches_Each_0_1_Of_Its_5_Seconds_For_2_Runes(string? value, double amount, double seconds, int touches, double cost)
    {
        var (ctx, hero, enemy) = Fight([], [Ability("dawnbreaker_orb", "resource_fraction_gain_per_hit", 0), .. value != null ? [Ability("dawnbreaker_orb", value, amount)] : Array.Empty<EngineOverride>()]);
        var rolls = new ForcedProcs(ctx.Outcomes, _ => null);
        ctx.Outcomes = rolls;
        Assert.Equal(cost, hero.DawnbreakerOrb.RuneCostNow(ctx));
        hero.DawnbreakerOrb.Execute(ctx, enemy);
        Assert.Equal(3 - cost, hero.RunesHeld, 9);
        Assert.Equal(seconds, hero.DawnbreakerOrb.LifetimeSeconds, 9);
        RunTo(ctx, seconds + 1);
        Assert.Equal(touches, rolls.ChancesOf(DawnbreakerOrb.OrbHitProcKey).Count);
    }

    [Theory]
    [InlineData(null, 0.0, 0.885, 0.087, 0.699, 7.25)]
    [InlineData("outward_hits_per_enemy", 0.5, 0.5, 0.087, 0.699, 7.25)]
    [InlineData("turn_hits_per_enemy", 0.5, 0.885, 0.5, 0.699, 7.25)]
    [InlineData("return_hits_per_enemy", 0.5, 0.885, 0.087, 0.5, 7.25)]
    [InlineData("return_seconds", 4.25, 0.885, 0.087, 0.699, 9.25)]
    [InlineData("return_start_seconds", 5.25, 0.885, 0.087, 0.699, 7.25)]
    [InlineData("outward_seconds", 1.75, 0.885, 0.087, 0.699, 7.25)]
    public void The_Orbs_Chances_Add_Up_To_0_885_0_087_And_0_699_Hits_An_Enemy(string? value, double amount, double outward, double turn, double back, double seconds)
    {
        var hero = Fight([], value != null ? [Ability("dawnbreaker_orb", value, amount)] : []).Hero;
        hero.DawnbreakerOrb.ReturnPass = true;
        Assert.Equal(seconds, hero.DawnbreakerOrb.LifetimeSeconds, 9);
        const double Step = 0.001;
        var sum = 0.0;
        for (var at = Step / 2; at < seconds; at += Step) sum += hero.DawnbreakerOrb.HitChance(at) * Step / 0.1;
        Assert.Equal(outward + turn + back, sum, 3);
    }

    [Theory]
    [InlineData(null, 0.0, 0.5, 2.0, 0.5, 2.5, 1500.0)]
    [InlineData("heal_scale_min", 0.9, 0.9, 2.0, 0.5, 2.5, 1500.0)]
    [InlineData("heal_scale_max", 1.1, 0.5, 1.1, 0.5, 2.5, 1500.0)]
    [InlineData("damage_scale_min", 1.0, 0.5, 2.0, 1.0, 2.5, 1500.0)]
    [InlineData("damage_scale_max", 5.0, 0.5, 2.0, 0.5, 5.0, 1500.0)]
    [InlineData("damage_factor_divider", 300.0, 0.5, 2.0, 0.5, 2.5, 300.0)]
    public void The_Orbs_Scales_Are_0_5_To_2_And_0_5_To_2_5(string? value, double amount, double leastHeal, double mostHeal, double leastDamage, double mostDamage, double divider)
    {
        EngineOverride[] lines = value != null ? [Ability("dawnbreaker_orb", value, amount)] : [];
        var (ctx, few, _) = Fight([], [OfVigour("stamina_to_max_health_multiplier", 1), .. lines]);
        Assert.Equal(mostHeal, few.DawnbreakerOrb.HealScale(ctx.Party[1]));
        var (other, many, _) = Fight([], [OfVigour("stamina_to_max_health_multiplier", 10_000), .. lines]);
        Assert.Equal(leastHeal, many.DawnbreakerOrb.HealScale(other.Party[1]));
        var (own, hero, _) = Fight([], lines);
        double Scale(double health) => hero.DawnbreakerOrb.DamageScale(own.AddEnemy(9, 1, "Other", maxHealth: health));
        Assert.Equal(leastDamage, Scale(1));
        Assert.Equal(mostDamage, Scale(1e12));
        Assert.Equal(1.2, Scale(1.2 * 52.158 * divider), 9);
    }

    [Fact]
    public void Circle_And_Blast_Reach_Their_Tuned_Members()
    {
        static void Check(double circle, double blast, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([], lines);
            var requested = new Dictionary<int, double>();
            ctx.Outcomes = new MemberCounts(ctx.Outcomes, requested);
            hero.CircleOfLight.Execute(ctx, enemy);
            hero.RadiantBlast.Execute(ctx, enemy);
            Assert.Equal(circle, requested[CircleOfLight.AbilityId]);
            Assert.Equal(blast, requested[RadiantBlast.AbilityId]);
        }
        Check(3.182, 3.071);
        Check(1, 2, Ability("circle_of_light", "members_healed", 1), Ability("radiant_blast", "members_healed", 2));
    }

    private sealed class MemberCounts(IOutcomeSource inner, Dictionary<int, double> requested) : OutcomeSourceDecorator(inner)
    {
        public override IReadOnlyList<PartyMember> SelectMembers(int healLogId, IReadOnlyList<PartyMember> candidates, double members, SimulationContext ctx)
        {
            requested[healLogId] = members;
            return base.SelectMembers(healLogId, candidates, members, ctx);
        }
    }

    [Theory]
    [InlineData(null, 5.0)]
    [InlineData(2, 2.0)]
    public void Radiant_Blast_Falls_Off_Past_5_Enemies(int? threshold, double full)
    {
        double Hit(int enemies)
        {
            var (ctx, hero, enemy) = FightOf([], enemies, threshold is { } amount ? [Ability("radiant_blast", "target_count_threshold", amount)] : []);
            var hits = Hits(hero, RadiantBlast.AbilityId);
            hero.RadiantBlast.Execute(ctx, enemy);
            Assert.Equal(enemies, hits.Count);
            return hits[0];
        }
        Assert.Equal(Math.Sqrt(full / 9), Hit(9) / Hit(1), 6);
    }

    [Fact]
    public void Ceremony_Of_Lights_5_Seconds_0_9_And_Second_Pulse_Change()
    {
        static void Check(double seconds, double taken, double pulse, int members, params EngineOverride[] lines)
        {
            var fight = Fight([CeremonyOfLight.TalentId], [Ability("circle_of_light", "members_healed", 4), .. lines]);
            var (ctx, hero, enemy) = fight;
            var heals = Heals(hero, CircleOfLight.AbilityId);
            hero.CircleOfLight.Execute(ctx, enemy);
            Assert.Equal(4, heals.Count);
            Assert.Equal(seconds, SecondsOf(fight, CeremonyOfLight.Buff, hero));
            Assert.Equal(taken, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
            heals.Clear();
            RunTo(ctx, seconds - 0.1);
            Assert.Empty(heals);
            RunTo(ctx, seconds + 0.1);
            Assert.InRange(heals.Count, members - 1, members);
            Assert.All(heals, heal => Assert.Equal(11.466 * Int(hero) * pulse, heal.Raw, 6));
        }
        Check(5, 0.9, 0.5, 3);
        Check(8, 0.6, 2, 1, Talent("ceremony_of_light", "damage_reduction_aoe_duration", 8), Talent("ceremony_of_light", "damage_reduction_reduction_multiplier", 0.6),
            Talent("ceremony_of_light", "damage_reduction_second_pulse_healing_multiplier", 2), Talent("ceremony_of_light", "second_pulse_members", 1));
    }

    [Fact]
    public void Divine_Lights_3_Blasts_4_Stacks_And_Twice_The_Healing_Change()
    {
        static void Check(int blasts, int stacks, double power, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([DivineLight.TalentId], lines);
            for (var i = 0; i < blasts - 1; i++) hero.RadiantBlast.Execute(ctx, enemy);
            Assert.False(hero.Auras.HasAura(DivineLight.Buff, ctx.CurrentTime));
            for (var i = 0; i < 20; i++) hero.RadiantBlast.Execute(ctx, enemy);
            Assert.Equal(stacks, hero.Auras.GetStacks(DivineLight.Buff, ctx.CurrentTime));
            var heals = Heals(hero, CircleOfLight.AbilityId);
            hero.CircleOfLight.Execute(ctx, enemy);
            Assert.NotEmpty(heals);
            Assert.All(heals, heal => Assert.Equal(11.466 * Int(hero) * power, heal.Raw, 6));
        }
        Check(3, 4, 2);
        Check(5, 2, 7, Talent("divine_light", "stacks_at_proc", 5), Talent("divine_light", "buff_max_stacks", 2), Talent("divine_light", "power_multiplier", 7));
    }

    [Theory]
    [InlineData(null, 0.0, 8, 0.5)]
    [InlineData("hot_duration", 6.0, 4, 0.5)]
    [InlineData("hot_period", 5.0, 2, 0.5)]
    [InlineData("heal_to_hot_scaler", 0.8, 8, 0.8)]
    [InlineData("hot_duration", 0.0, 0, 0.0)]
    [InlineData("hot_period", 24.0, 0, 0.0)]
    public void Enduring_Light_Heals_0_5_Of_A_Circle_Each_1_5_Of_12_Seconds(string? value, double amount, int ticks, double share)
    {
        var (ctx, hero, enemy) = Fight([EnduringLight.TalentId], value != null ? [Talent("enduring_light", value, amount)] : []);
        var heals = Heals(hero, CircleOfLight.AbilityId);
        hero.CircleOfLight.Execute(ctx, enemy);
        var direct = heals.Where(heal => heal.Member == ctx.Party[0]).ToList();
        if (direct.Count == 0) direct = [heals[0]];
        var member = direct[0].Member;
        RunTo(ctx, 30);
        var later = heals.Where(heal => heal.Member == member && heal.Time > 0).ToList();
        Assert.Equal(ticks, later.Count);
        Assert.Equal(share * direct[0].Raw, later.Sum(heal => heal.Raw), 6);
    }

    [Theory]
    [InlineData(null, 0.0, 4, 0.02, 12.0, 0.2)]
    [InlineData("mana_regen_buff_duration", 6.0, 2, 0.02, 6.0, 0.2)]
    [InlineData("mana_regen_buff_tick_interval", 6.0, 2, 0.02, 12.0, 0.2)]
    [InlineData("mana_regen_buff_mana_regen_per_tick_in_percentage", 0.01, 4, 0.01, 12.0, 0.2)]
    [InlineData("mana_regen_buff_stat_bonus_increase", 0.5, 4, 0.02, 12.0, 0.5)]
    public void Expansive_Mind_Gives_0_02_Of_The_Tuned_Maximum_Mana_Each_3_Of_12_Seconds(string? value, double amount, int ticks, double share, double seconds, double spirit)
    {
        var fight = Fight([ExpansiveMind.TalentId],
            [OfVigour("mana_regen_rate", 0), OfVigour("max_mana", 2880), .. value != null ? [Talent("expansive_mind", value, amount)] : Array.Empty<EngineOverride>()]);
        var (ctx, hero, enemy) = fight;
        ctx.Outcomes = new ForcedProcs(ctx.Outcomes, key => key == ExpansiveMind.ProcKey ? true : null);
        var plain = hero.SpiritPercent(ctx.CurrentTime);
        hero.SpendMana(1000, ctx);
        hero.Dawnflare.Execute(ctx, enemy);
        var held = hero.ManaHeld;
        Assert.Equal(seconds, SecondsOf(fight, ExpansiveMind.Buff, hero));
        Assert.Equal(spirit, hero.SpiritPercent(ctx.CurrentTime) - plain, 9);
        RunTo(ctx, 20);
        Assert.Equal(ticks * share * 2880, hero.ManaHeld - held, 6);
    }

    [Fact]
    public void Enlightened_Souls_1_25_And_Radiant_Blasts_3_Seconds_Change()
    {
        static void Check(double power, double seconds, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([EnlightenedSoul.TalentId], lines);
            hero.LuminousBarrier.Execute(ctx, enemy);
            hero.RuneOfRenewal.Execute(ctx, enemy);
            Assert.Equal(12.128 * Int(hero) * power, ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
            RunTo(ctx, 8);
            hero.RadiantBlast.Execute(ctx, enemy);
            Assert.Equal(12 + seconds, Assert.Single(ctx.HeroMember.Absorbs).EndTime.TotalSeconds, 6);
            Assert.Equal(22 + seconds, hero.RuneOfRenewal.RuneRemains(ctx.HeroMember, ctx.CurrentTime), 6);
        }
        Check(1.25, 3);
        Check(2, 6, Talent("enlightened_soul", "dot_hot_extension_do_t_hot_coefficient_scaler", 2), Ability("radiant_blast", "hot_extension_duration_increase", 6));
    }

    [Fact]
    public void Meticulous_Runesmiths_9_Intellect_12_Seconds_And_0_5_Change()
    {
        static void Check(double limit, double seconds, double scaler, double share, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([MeticulousRunesmith.TalentId], [Ability("dawnbreaker_orb", "heals_per_cast", 1000), .. lines]);
            var heals = Heals(hero, DawnbreakerOrb.AbilityId);
            hero.DawnbreakerOrb.Execute(ctx, enemy);
            var absorb = Assert.Single(ctx.HeroMember.Absorbs);
            Assert.Equal(share * heals.First(heal => heal.Member == ctx.HeroMember).Raw, absorb.Amount, 6);
            Assert.Equal(seconds, absorb.EndTime.TotalSeconds, 6);
            Assert.Equal(scaler, absorb.ConsumptionScaler);
            RunTo(ctx, 4);
            Assert.Equal(limit * Int(hero) * (1 + hero.Expertise(ctx.CurrentTime)), ctx.HeroMember.AbsorbAmount(ctx.CurrentTime), 6);
        }
        Check(9, 12, 0.5, 0.5);
        Check(4, 20, 0.8, 0.25, Talent("meticulous_runesmith", "absorb_value_intellect_limit", 4), Talent("meticulous_runesmith", "absorb_duration", 20),
            Talent("meticulous_runesmith", "absorb_consumption_scaler", 0.8), Talent("meticulous_runesmith", "heal_to_absorb_scaler", 0.25));
    }

    [Fact]
    public void Ruptured_Soul_Takes_0_16_Of_The_Ticks_And_0_5_Of_The_Runes_Left()
    {
        static void Check(double damage, double runes, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = FightOf([RupturedSoul.TalentId], 2, lines);
            var remnants = Hits(hero, Soulbrand.RemnantLogId);
            var bursts = Hits(hero, RupturedSoul.TalentId);
            hero.Soulbrand.Execute(ctx, enemy);
            var held = hero.RunesHeld;
            ctx.RemoveEnemy(enemy, defeated: true, died: true);
            var ticks = 8 * (1 + hero.GetHaste(ctx.CurrentTime));
            Assert.Equal(damage * ticks * remnants[0] / 3, Assert.Single(bursts), 1e-3 * bursts[0]);
            Assert.Equal(runes * ticks, hero.RunesHeld - held, 4);
        }
        Check(0.16, 0.5 * 0.0375);
        Check(0.5, 0.2 * 0.0375, Talent("ruptured_soul", "damage_to_aoe_remaining_damage_multiplier", 0.5),
            Talent("ruptured_soul", "damage_to_aoe_resource_gain_multiplier", 0.2));
        Check(0.16, 0.5 * 0.1, Ability("soulbrand", "resource_fraction_gain_per_tick", 0.1));
    }

    [Fact]
    public void Free_Greater_Heals_Of_0_2_And_0_25_Change()
    {
        static void Check(double triage, double strider, params EngineOverride[] lines)
        {
            var (ctx, hero, _) = Fight([MasterOfTriage.TalentId], lines.Where(line => line.Record == "master_of_triage").ToArray());
            var heals = Heals(hero, GreaterHeal.AbilityId);
            hero.GainRunes(2, ctx);
            Assert.Equal([triage, triage], heals.Select(heal => Math.Round(heal.Raw / (16.524 * Int(hero)), 9)));
            var (other, orbs, enemy) = Fight([DawnStrider.TalentId], lines.Where(line => line.Record == "dawn_strider").ToArray());
            var free = Heals(orbs, GreaterHeal.AbilityId);
            orbs.DawnbreakerOrb.Execute(other, enemy);
            Assert.Equal([strider, strider], free.Select(heal => Math.Round(heal.Raw / (16.524 * Int(orbs)), 9)));
        }
        Check(0.2, 0.25);
        Check(0.7, 0.9, Talent("master_of_triage", "damage_multiplier", 0.7), Talent("dawn_strider", "heal_multiplier", 0.9));
    }

    [Fact]
    public void Runic_Revelations_1_25_Lengthens_The_Tuned_Durations()
    {
        static void Check(double rune, double barrier, double brand, params EngineOverride[] lines)
        {
            var hero = Fight([RunicRevelations.TalentId], lines).Hero;
            Assert.Equal(rune, hero.RuneOfRenewal.DurationSeconds, 9);
            Assert.Equal(barrier, hero.LuminousBarrier.DurationSeconds, 9);
            Assert.Equal(brand, hero.Soulbrand.DurationSeconds, 9);
        }
        Check(37.5, 15, 30);
        Check(60, 24, 20, Talent("runic_revelations", "runes_talent_increased_duration_duration_multiplier", 2), Ability("soulbrand", "duration", 10));
    }

    [Fact]
    public void Grand_Design_Is_A_Record_Of_A_Build_Without_Talents()
    {
        EngineOverride[] lines = [Ability("grand_design", "targets", 2)];
        Assert.Null(new OverrideCheck(Build(), lines).Problem(lines[0]));
    }

    private static MonteCarloResult Sim(Hero hero, int enemies) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100, Party = Others });

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void The_Sweeps_Fight_Casts_Every_Ability_Of_Vigour(int enemies)
    {
        var hero = (Vigour)HeroImporter.Import(Build(EveryTalent), EngineOverrides.None);
        var cast = new HashSet<string>();
        var dealt = new HashSet<int>();
        var grandDesigns = 0;
        hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.Name);
        hero.OnDamageDealt += (in hit) => dealt.Add(hit.AbilityId);
        hero.RunesSpent += (_, runes) => grandDesigns += runes == 2 ? 1 : 0;
        Sim(hero, enemies);
        Assert.Empty(hero.Abilities.OfType<VigourAbility>().Select(ability => ability.Name).Except(cast));
        Assert.Contains(1001315, dealt);
        Assert.Contains(1002432, dealt);
        Assert.Contains(992, dealt);
        Assert.True(grandDesigns > 0);
    }

    [Theory]
    [MemberData(nameof(VigourValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(VigourValues, found => found.Record.Name == record && found.Slug == slug);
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
