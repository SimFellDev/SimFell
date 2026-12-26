using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class AeonaOverrideTests
{
    private const string EveryAbility = """
        actions=/epoch_break
        actions+=/fleeting_hour,if=dot.echoes_of_ruin.ticking
        actions+=/time_skip
        actions+=/intercession
        actions+=/revert_magic,if=time<6
        actions+=/flash_revision,if=buff.quickening.up|time>24
        actions+=/unfolding_doom
        actions+=/entropys_claim
        actions+=/echoes_of_ruin,if=!dot.echoes_of_ruin.ticking
        actions+=/temporal_barrage,target_if=min:member.health.pct,if=time>12
        actions+=/temporal_barrage
        actions+=/oblivion,if=time<10
        actions+=/amend_fate,if=time<18
        actions+=/restore_continuity,if=time<24
        actions+=/oblivion,if=time>24
        actions+=/time_shard
        """;

    private static readonly PartyMemberSpec[] Others =
    [
        new("Tanky", Role.Tank, "Xavian", 600, 700),
        new("Frosty", Role.Dps, "Rime", 500, 300),
        new("Sparky", Role.Dps, "Ardeos", 500, 300),
    ];

    private static readonly int[] EveryTalent = [.. Aeona.HeroTalentTree.Select(slot => slot.TalentId)];

    private readonly record struct AeonaFight(SimulationContext Ctx, Aeona Hero, EnemyTarget Enemy);

    private static CharacterBuild Build(int[] talents, params int[] legendaries) =>
        new() { Hero = "Aeona", PrimaryStat = 200, Stamina = 500, Talents = [.. talents], LegendaryItemIds = [.. legendaries] };

    private static AeonaFight Fight(int[] talents, params EngineOverride[] lines) => FightOf(Build(talents), 1, lines);

    private static AeonaFight FightOf(CharacterBuild build, int enemies, params EngineOverride[] lines)
    {
        Assert.All(lines, line => Assert.Contains(AeonaValues, value => value.IsNamedBy(line) && value.InRange(line.Amount)));
        var hero = (Aeona)HeroImporter.Import(build, EngineOverrides.Of(lines));
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty(Others);
        ctx.Outcomes = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes)) { Outcome = new HealOutcome(false, 1.0) };
        for (var i = 1; i <= enemies; i++) ctx.AddEnemy(i, 1, $"Enemy {i}", maxHealth: 100_000_000);
        if (enemies > 0) hero.CurrentTarget = ctx.AllEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        return new AeonaFight(ctx, hero, hero.CurrentTarget);
    }

    private static EngineOverride Ability(string record, string value, double amount) => new(OverrideKind.Ability, record, value, amount);

    private static EngineOverride Talent(string record, string value, double amount) => new(OverrideKind.Talent, record, value, amount);

    private static EngineOverride OfAeona(string value, double amount) => new(OverrideKind.Hero, "aeona", value, amount);

    private static EngineOverride OfFate(string value, double amount) => new(OverrideKind.Hero, "deferred_fate", value, amount);

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<double> Hits(Aeona hero, int logId)
    {
        var hits = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == logId) hits.Add(hit.IsCrit ? hit.Amount / 2 : hit.Amount);
        };
        return hits;
    }

    private static List<double> Heals(Aeona hero, Ability by)
    {
        var heals = new List<double>();
        hero.OnHealingDone += (done, ability, _, _) => { if (ability == by) heals.Add(done.Raw); };
        return heals;
    }

    private static void Wound(SimulationContext ctx)
    {
        foreach (var member in ctx.Party) member.Health.Lose(member.Health.Max * 0.9, ctx);
    }

    private static double HitFor(AeonaFight fight, PartyMember member, double amount)
    {
        member.Health.Set(member.Health.Max, fight.Ctx);
        return fight.Ctx.DealDamageTo(member, new IncomingHit(fight.Enemy, 1, "Hit", amount, DamageSchool.Magic, TestFlags.NoRoll, false)).Absorbed;
    }

    private static double SecondsOf(AeonaFight fight, AuraDef aura, Actor on) => on.Auras.Get(aura, fight.Ctx.CurrentTime)!.Duration.TotalSeconds;

    private static IEnumerable<TunedValue> AeonaValues =>
        TunedValues.All.Where(value => value.Record.Namespace!.StartsWith(typeof(Aeona).Namespace!, StringComparison.Ordinal));

    public static TheoryData<string, string> AeonaValueNames
    {
        get
        {
            var names = new TheoryData<string, string>();
            foreach (var value in AeonaValues) names.Add(value.Record.Name, value.Slug);
            return names;
        }
    }

    [Fact]
    public void Aeonas_1440_Mana_And_0_Of_100_Chrona_Are_The_Tuned_Start_And_Maximum()
    {
        static void Check(double mana, double mostMana, double chrona, double mostChrona, params EngineOverride[] lines)
        {
            var hero = Fight([], lines).Hero;
            Assert.Equal(mana, hero.ManaHeld);
            Assert.Equal(mostMana, hero.Resources.Get(Aeona.Mana).Max);
            Assert.Equal(chrona, hero.ChronaHeld);
            Assert.Equal(mostChrona, hero.Resources.Get(Aeona.Chrona).Max);
        }
        Check(1440, 1440, 0, 100);
        Check(720, 2880, 50, 200, OfAeona("mana", 720), OfAeona("max_mana", 2880), OfAeona("resources", 50), OfAeona("max_resources", 200));
        Check(1000, 1000, 0, 100, OfAeona("max_mana", 1000));
    }

    [Fact]
    public void Chrona_Costs_Are_The_Tuned_Shares_Of_The_Tuned_Maximum()
    {
        static void Check(double amend, double oblivion, double restore, params EngineOverride[] lines)
        {
            var hero = Fight([], lines).Hero;
            Assert.Equal(amend, hero.AmendFate.ChronaCost);
            Assert.Equal(oblivion, hero.Oblivion.ChronaCost);
            Assert.Equal(restore, hero.RestoreContinuity.ChronaCost);
        }
        Check(30, 30, 50);
        Check(60, 60, 100, OfAeona("max_resources", 200));
        Check(30, 10, 50, Ability("oblivion", "resource_cost_in_percentage", 0.1));
    }

    [Theory]
    [InlineData(1, null, 0.0, 7.2)]
    [InlineData(1, "mana_regen_rate", 0.001, 14.4)]
    [InlineData(1, "mana_regen_tick_time", 0.2, 3.6)]
    [InlineData(1, "out_of_combat_mana_regen_tick_time", 0.2, 7.2)]
    [InlineData(1, "max_mana", 2880.0, 14.4)]
    [InlineData(0, null, 0.0, 51.84)]
    [InlineData(0, "out_of_combat_mana_regen_rate", 0.0072, 103.68)]
    [InlineData(0, "out_of_combat_mana_regen_tick_time", 0.2, 25.92)]
    public void Aeonas_Mana_A_Second_Changes(int enemies, string? value, double amount, double perSecond)
    {
        var (ctx, hero, _) = FightOf(Build([]), enemies, value != null ? [OfAeona(value, amount)] : []);
        Assert.Equal(perSecond, hero.ManaRegen.PerSecond(ctx), 9);
        hero.Resources.Consume(Aeona.Mana, 700);
        var held = hero.ManaHeld;
        RunTo(ctx, 6.001);
        Assert.Equal(held + 6.0 * perSecond, hero.ManaHeld, 6);
    }

    [Fact]
    public void Clairvoyances_12_Seconds_And_3_Stacks_And_The_Shells_0_9_Change()
    {
        static void Check(double seconds, int stacks, double taken, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            fight.Hero.Auras.Apply(Aeona.Clairvoyance, fight.Ctx.CurrentTime, 9);
            Assert.Equal(seconds, SecondsOf(fight, Aeona.Clairvoyance, fight.Hero));
            Assert.Equal(stacks, fight.Hero.Auras.GetStacks(Aeona.Clairvoyance, fight.Ctx.CurrentTime));
            Assert.Equal(taken, fight.Ctx.MemberStat(fight.Ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
        }
        Check(12.0, 3, 0.9);
        Check(30.0, 5, 0.45, OfAeona("clairvoyance_seconds", 30), OfAeona("clairvoyance_max_stacks", 5),
            OfAeona("chronomatic_shell_incoming_damage_multiplier", 0.45));
    }

    [Fact]
    public void Deferred_Fate_Staggers_0_3_Of_A_Hit_Over_5_Ticks_Of_3_Seconds()
    {
        static void Check(double staggered, double[] expected, double seconds, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, _) = fight;
            var member = ctx.Party[2];
            var ticks = new List<double>();
            var last = 0.0;
            hero.DeferredFate.Ticked += (_, ticked, amount) =>
            {
                if (ticked != member) return;
                ticks.Add(Math.Round(amount, 6));
                last = ctx.CurrentTime.TotalSeconds;
            };
            Assert.Equal(staggered, HitFor(fight, member, 1000), 6);
            Assert.Equal(staggered, hero.DeferredFate.StaggerOf(member), 6);
            RunTo(ctx, 40);
            Assert.Equal(expected, ticks);
            Assert.Equal(seconds, last, 3);
        }
        Check(300, [60, 60, 60, 60, 60], 15.0);
        Check(500, [125, 125, 125, 125], 4.0, OfFate("stagger_share", 0.5), OfFate("buckets", 4), OfFate("tick_seconds", 1));
        Check(0, [], 0.0, OfFate("buckets", 0));
    }

    [Theory]
    [InlineData(null, 0.6)]
    [InlineData(0.4, 0.4)]
    public void Deferred_Fate_Holds_0_6_Of_Maximum_Health(double? share, double held)
    {
        var fight = Fight([], share is { } amount ? [OfFate("max_health_share", amount)] : []);
        var member = fight.Ctx.Party[2];
        for (var i = 0; i < 3; i++) HitFor(fight, member, 0.9 * member.Health.Max);
        Assert.Equal(held * member.Health.Max, fight.Hero.DeferredFate.StaggerOf(member), 6);
    }

    [Fact]
    public void Deferred_Fate_And_Converging_Timelines_Are_Records_Of_A_Build_Without_Talents()
    {
        EngineOverride[] lines = [OfFate("stagger_share", 0.5), Ability("converging_timelines", "seconds", 2)];
        var check = new OverrideCheck(Build([]), lines);
        Assert.All(lines, line => Assert.Null(check.Problem(line)));
    }

    [Fact]
    public void Converging_Timelines_0_5_Seconds_And_Twice_The_Recovery_Change()
    {
        static void Check(double seconds, double recovery, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            var plain = hero.Auras.Fold(StatType.CooldownRecovery, 1.0, ctx.CurrentTime);
            hero.GainChrona(ctx, 30);
            hero.Oblivion.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, ConvergingTimelines.Buff, hero));
            Assert.Equal(recovery, hero.Auras.Fold(StatType.CooldownRecovery, 1.0, ctx.CurrentTime) - plain, 9);
        }
        Check(0.5, 1.0);
        Check(4.0, 2.0, Ability("converging_timelines", "seconds", 4), Ability("converging_timelines", "cooldown_recovery_multiplier", 3));
    }

    [Theory]
    [InlineData(null, 0.0, 7, 0.562)]
    [InlineData("dot_duration", 42.0, 14, 0.562)]
    [InlineData("dot_tick_interval", 7.0, 3, 0.562)]
    [InlineData("dot_tick_interval", 5.25, 4, 0.562)]
    [InlineData("dot_intellect_coefficient", 1.124, 7, 1.124)]
    [InlineData("dot_duration", 0.0, 0, 0.562)]
    public void Echoes_Of_Ruins_Dot_Follows_Its_21_Seconds_3_Seconds_And_0_562(string? value, double amount, int ticks, double coefficient)
    {
        var (ctx, hero, enemy) = Fight([], value != null ? [Ability("echoes_of_ruin", value, amount)] : []);
        var hits = Hits(hero, LogIds.Effect(EchoesOfRuin.SplintersEffectId));
        hero.EchoesOfRuin.Execute(ctx, enemy);
        RunTo(ctx, 60);
        Assert.Equal(ticks, hits.Count);
        Assert.All(hits, hit => Assert.Equal(coefficient * hero.PrimaryAttribute(SimTime.Zero) * 1.1, hit, 6));
        Assert.False(enemy.Auras.HasAura(hero.EchoesOfRuin.Splinters.Debuff, ctx.CurrentTime));
    }

    [Theory]
    [InlineData(null, 3, 9)]
    [InlineData("targets", 5, 9)]
    [InlineData("enhanced", 3, 4)]
    public void Echoes_Of_Ruin_Strikes_3_Enemies_And_20_With_Continuum_Shift(string? value, int plain, int enhanced)
    {
        const string Most = "casted_projectile_damage_increase_debuff_talent_damage_ability_buff_instant_single_target_damage_and_dot_max_targets";
        EngineOverride[] lines = value switch
        {
            "targets" => [Ability("echoes_of_ruin", "targets", 5)],
            "enhanced" => [Talent("continuum_shift", Most, 4)],
            _ => [],
        };
        var (ctx, hero, enemy) = FightOf(Build([ContinuumShift.TalentId]), 9, lines);
        var hits = Hits(hero, EchoesOfRuin.AbilityId);
        hero.EchoesOfRuin.Execute(ctx, enemy);
        Assert.Equal(plain, hits.Count);
        hits.Clear();
        hero.UnfoldingDoom.Execute(ctx, enemy);
        hero.EchoesOfRuin.Execute(ctx, enemy);
        Assert.Equal(enhanced, hits.Count);
    }

    [Theory]
    [InlineData(null, 0.5)]
    [InlineData(0.2, 0.2)]
    [InlineData(0.0, 0.0)]
    public void Karmic_Dispersion_Heals_Every_Member_For_0_5_Of_Entropys_Claim(double? share, double healed)
    {
        var (ctx, hero, enemy) = Fight([KarmicDispersion.TalentId], share is { } amount ? [Talent("karmic_dispersion", "mass_relay_share", amount)] : []);
        Wound(ctx);
        var dealt = 0.0;
        hero.OnDamageDealt += (in DamageContext hit) => dealt += hit.Amount;
        var heals = Heals(hero, hero.EntropysClaim);
        hero.EntropysClaim.Execute(ctx, enemy);
        Assert.True(dealt > 0);
        Assert.Equal(4 * healed * dealt, heals.Sum(), 6);
    }

    [Theory]
    [InlineData(null, 0.0, 5)]
    [InlineData("duration", 9.0, 7)]
    [InlineData("period", 3.0, 3)]
    [InlineData("duration", 0.0, 0)]
    public void Entropys_Claim_Ticks_Each_1_5_Of_Its_6_Seconds(string? value, double amount, int ticks)
    {
        var (ctx, hero, enemy) = Fight([], value != null ? [Ability("entropys_claim", value, amount)] : []);
        var hits = Hits(hero, LogIds.Effect(EntropysClaim.ErosionEffectId));
        hero.EntropysClaim.Execute(ctx, enemy);
        RunTo(ctx, 30);
        Assert.Equal(ticks, hits.Count);
    }

    [Fact]
    public void Epoch_Breaks_6_Seconds_And_0_5_Stagger_Change_Its_Auras_And_Its_Release_Together()
    {
        static void Check(double seconds, double share, double released, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            Wound(ctx);
            hero.GainResource(Hero.SpiritPoints, 100, ctx);
            hero.EpochBreak.Execute(ctx, enemy);
            var member = ctx.Party[2];
            Assert.Equal(seconds, SecondsOf(fight, EpochBreak.Buff, hero));
            Assert.Equal(seconds, SecondsOf(fight, EpochBreak.MemberBuff, member.Actor));
            Assert.Equal(share, hero.DeferredFate.ShareOverride(member, ctx.CurrentTime));
            var gathered = Heals(hero, hero.FlashRevision);
            var heals = Heals(hero, hero.EpochBreak);
            hero.FlashRevision.Execute(ctx, enemy);
            RunTo(ctx, seconds - 0.1);
            Assert.Empty(heals);
            RunTo(ctx, seconds + 0.1);
            Assert.Equal(4, heals.Count);
            Assert.All(heals, heal => Assert.Equal(released * gathered[0], heal, 6));
        }
        Check(6.0, 0.5, 1.0);
        Check(10.0, 0.8, 2.0, Ability("epoch_break", "duration", 10), Ability("epoch_break", "paused_deferred_fate_share", 0.8),
            Ability("epoch_break", "gathered_healing_to_outgoing_healing_multiplier", 2));
    }

    [Fact]
    public void Fleeting_Hours_15_Seconds_And_1_5_Recovery_Change_Its_Aura()
    {
        static void Check(double seconds, double recovery, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            hero.FleetingHour.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, FleetingHour.Buff, hero));
            Assert.Equal(recovery, hero.Auras.Fold(StatType.CooldownRecovery, 1.0, ctx.CurrentTime), 9);
            RunTo(ctx, seconds - 0.1);
            Assert.True(hero.FleetingHour.IsReady(ctx.CurrentTime));
            RunTo(ctx, seconds + 0.1);
            Assert.False(hero.FleetingHour.IsReady(ctx.CurrentTime));
        }
        Check(15.0, 1.5);
        Check(5.0, 3.0, Ability("fleeting_hour", "duration", 5), Ability("fleeting_hour", "additional_cooldown_recovery", 3));
    }

    [Fact]
    public void Fleeting_Hour_Of_0_Seconds_Is_On_Cooldown_At_Once()
    {
        var (ctx, hero, enemy) = Fight([], Ability("fleeting_hour", "duration", 0));
        RunTo(ctx, 1);
        hero.FleetingHour.Execute(ctx, enemy);
        Assert.False(hero.FleetingHour.IsActive(ctx.CurrentTime));
        Assert.False(hero.FleetingHour.IsReady(ctx.CurrentTime));
    }

    [Fact]
    public void Unfolding_Dooms_20_Seconds_And_1_2_Damage_Taken_Change_With_Hastening_Doom_And_Chrono_Trigger()
    {
        static void Check(double seconds, double taken, double haste, int[] legendaries, params EngineOverride[] lines)
        {
            var fight = FightOf(Build([HasteningDoom.TalentId], legendaries), 1, lines);
            var (ctx, hero, enemy) = fight;
            var plain = hero.GetHaste(ctx.CurrentTime);
            hero.UnfoldingDoom.Execute(ctx, enemy);
            Assert.Equal(seconds, SecondsOf(fight, UnfoldingDoom.Debuff, enemy), 9);
            Assert.Equal(seconds, SecondsOf(fight, HasteningDoom.Buff, hero), 9);
            Assert.Equal(taken, hero.DamageMultiplierAgainst(enemy, ctx.CurrentTime) / hero.DamageMultiplierAgainst(null, ctx.CurrentTime), 9);
            Assert.Equal(haste, hero.GetHaste(ctx.CurrentTime) - plain, 9);
        }
        Check(20.0, 1.2, 0.2, []);
        Check(15.0, 1.2, 0.2, [ChronoTrigger.ChestItemId]);
        EngineOverride[] lines = [Ability("unfolding_doom", "debuff_seconds", 40), Ability("unfolding_doom", "damage_taken_multiplier", 1.5),
            Talent("hastening_doom", "instigator_buff_additional_haste", 0.5)];
        Check(40.0, 1.5, 0.5, [], lines);
        Check(30.0, 1.5, 0.5, [ChronoTrigger.ChestItemId], lines);
    }

    [Fact]
    public void Amend_Fate_Heals_Twice_And_Gives_0_32_Of_The_Tuned_Maximum_Mana()
    {
        static void Check(double heal, double mana, params EngineOverride[] lines)
        {
            var fight = Fight([], lines);
            var (ctx, hero, enemy) = fight;
            var self = ctx.HeroMember;
            var cleansed = HitFor(fight, self, 1000);
            hero.GainChrona(ctx, 30);
            hero.Resources.Consume(Aeona.Mana, 1000);
            var held = hero.ManaHeld;
            var heals = Heals(hero, hero.AmendFate);
            hero.AmendFate.Execute(ctx, enemy);
            Assert.Equal(heal * cleansed, Assert.Single(heals), 6);
            Assert.Equal(mana * cleansed / self.Health.Max, hero.ManaHeld - held, 6);
        }
        Check(2.0, 0.32 * 1440);
        Check(3.0, 0.5 * 2880, Ability("amend_fate", "stagger_to_heal_multiplier", 3),
            Ability("amend_fate", "stagger_removal_percentage_to_mana_gained_mana_factor", 0.5), OfAeona("max_mana", 2880));
    }

    [Fact]
    public void Chrona_Tap_Gives_0_013_Of_The_Tuned_Maximum_Mana_A_Stack_After_9_Seconds()
    {
        static void Check(double seconds, int stacks, double mana, params EngineOverride[] lines)
        {
            var fight = Fight([ChronaTap.TalentId], [OfAeona("mana_regen_rate", 0), .. lines]);
            var (ctx, hero, _) = fight;
            for (var i = 0; i < 12; i++) hero.RaiseChronaSpent(ctx, hero.Oblivion);
            Assert.Equal(stacks, hero.Auras.GetStacks(ChronaTap.Buff, ctx.CurrentTime));
            hero.Resources.Consume(Aeona.Mana, 1000);
            var held = hero.ManaHeld;
            RunTo(ctx, seconds - 0.1);
            Assert.Equal(held, hero.ManaHeld, 6);
            RunTo(ctx, seconds + 0.1);
            Assert.Equal(mana, hero.ManaHeld - held, 6);
        }
        Check(9.0, 10, 0.013 * 1440 * 10);
        Check(5.0, 4, 0.02 * 2880 * 4, Talent("chrona_tap", "spenders_to_mana_regen_duration", 5), Talent("chrona_tap", "spenders_to_mana_regen_max_stacks", 4),
            Talent("chrona_tap", "talent_spenders_to_mana_regen_mana_regen_multiplier", 0.02), OfAeona("max_mana", 2880));
    }

    [Theory]
    [InlineData(null, 0.0, 4, 0.025)]
    [InlineData("duration", 8.0, 8, 0.025)]
    [InlineData("duration", 0.0, 0, 0.025)]
    [InlineData("tick_interval", 2.0, 2, 0.025)]
    [InlineData("percentage_of_max_health", 0.01, 4, 0.01)]
    public void Echoes_Of_Divinity_Cleanses_0_025_Of_Maximum_Health_Each_Second_For_4_Seconds(string? value, double amount, int cleanses, double share)
    {
        var fight = Fight([EchoesOfDivinity.TalentId],
            [OfFate("tick_seconds", 30), .. value != null ? [Talent("echoes_of_divinity", "stagger_removal_over_time_" + value, amount)] : Array.Empty<EngineOverride>()]);
        var (ctx, hero, enemy) = fight;
        for (var i = 0; i < 3; i++) HitFor(fight, ctx.HeroMember, 20_000);
        hero.GainChrona(ctx, 30);
        hero.AmendFate.Execute(ctx, enemy);
        var held = hero.DeferredFate.StaggerOf(ctx.HeroMember);
        RunTo(ctx, 20);
        Assert.Equal(cleanses * share * hero.Stats.MaxHealth, held - hero.DeferredFate.StaggerOf(ctx.HeroMember), 6);
    }

    [Fact]
    public void Entropic_Bursts_10_Stacks_9_Seconds_And_0_41_Change_Its_Damage()
    {
        static void Check(int stacks, int ticks, double coefficient, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId], lines);
            var hits = Hits(hero, LogIds.Effect(EntropicBurst.EffectId));
            var burst = hero.Talents.OfType<EntropicBurst>().Single().Burst!;
            for (var i = 0; i < 12; i++) burst.Apply(ctx, enemy);
            RunTo(ctx, 40);
            Assert.Equal(ticks, hits.Count);
            Assert.All(hits, hit => Assert.Equal(stacks * coefficient * hero.PrimaryAttribute(SimTime.Zero) * 1.1, hit, 6));
        }
        Check(10, 6, 0.41);
        Check(4, 4, 0.82, Talent("entropic_burst", "max_stacks", 4), Talent("entropic_burst", "dot_aoe_dot_duration", 12),
            Talent("entropic_burst", "dot_aoe_dot_tick_interval", 3), Talent("entropic_burst", "dot_aoe_dot_intellect_coefficient", 0.82));
    }

    [Theory]
    [InlineData(null, 0.0, 4, 0.2)]
    [InlineData("duration", 12.0, 6, 0.2)]
    [InlineData("tick_interval", 4.0, 2, 0.2)]
    [InlineData("damage_multiplier", 0.5, 4, 0.5)]
    [InlineData("duration", 0.0, 0, 0.0)]
    public void Erasure_Deals_0_2_Of_Oblivion_Every_2_Seconds_For_8_Seconds(string? value, double amount, int ticks, double share)
    {
        var (ctx, hero, enemy) = Fight([Erasure.TalentId], value != null ? [Talent("erasure", value, amount)] : []);
        var dealt = 0.0;
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == Oblivion.AbilityId) dealt += hit.Amount; };
        var hits = Hits(hero, Erasure.DamageLogId);
        hero.GainChrona(ctx, 30);
        hero.Oblivion.Execute(ctx, enemy);
        RunTo(ctx, 30);
        Assert.Equal(ticks, hits.Count);
        Assert.Equal(share * dealt, hits.Sum(), 6);
    }

    [Fact]
    public void Oblivions_Embraces_8_Seconds_0_15_Limit_And_0_5_Scaler_Change_Its_Absorb()
    {
        static void Check(double seconds, double limit, double scaler, params EngineOverride[] lines)
        {
            var (ctx, hero, enemy) = Fight([OblivionsEmbrace.TalentId], [Talent("oblivions_embrace", "overheal_to_absorb_multiplier", 1000), .. lines]);
            var member = ctx.Party[2];
            member.Health.Set(member.Health.Max, ctx);
            hero.GainChrona(ctx, 30);
            hero.Oblivion.Execute(ctx, enemy);
            var absorb = Assert.Single(member.Absorbs, held => held.EffectId == OblivionsEmbrace.AbsorbEffectId);
            Assert.Equal(limit * member.Health.Max, absorb.Amount, 6);
            Assert.Equal(seconds, (absorb.EndTime - ctx.CurrentTime).TotalSeconds, 6);
            Assert.Equal(scaler, absorb.ConsumptionScaler);
        }
        Check(8.0, 0.15, 0.5);
        Check(20.0, 0.05, 0.8, Talent("oblivions_embrace", "duration", 20), Talent("oblivions_embrace", "max_health_based_absorb_limit", 0.05),
            Talent("oblivions_embrace", "absorb_consumption_scaler", 0.8));
    }

    [Fact]
    public void Resonant_Fates_100_Stacks_15_And_20_Seconds_And_0_88_Change()
    {
        static void Check(int stacks, double seconds, double exhausted, double taken, params EngineOverride[] lines)
        {
            var fight = Fight([ResonantFate.TalentId], lines);
            var (ctx, hero, enemy) = fight;
            var self = ctx.HeroMember;
            var plain = ctx.MemberStat(self, StatType.IncomingDamageMultiplier);
            HitFor(fight, self, 1000);
            hero.Auras.Apply(ResonantFate.Stacks, ctx.CurrentTime, 500);
            Assert.Equal(stacks, hero.Auras.GetStacks(ResonantFate.Stacks, ctx.CurrentTime));
            hero.GainChrona(ctx, 30);
            hero.AmendFate.Execute(ctx, enemy);
            Assert.False(hero.Auras.HasAura(ResonantFate.Stacks, ctx.CurrentTime));
            Assert.Equal(seconds, SecondsOf(fight, ResonantFate.Reduction, self.Actor));
            Assert.Equal(exhausted, SecondsOf(fight, ResonantFate.Exhausted, hero));
            Assert.Equal(taken, ctx.MemberStat(self, StatType.IncomingDamageMultiplier) / plain, 9);
        }
        Check(100, 15.0, 20.0, 0.88);
        Check(40, 30.0, 60.0, 0.5, Talent("resonant_fate", "stacks_to_consume", 40), Talent("resonant_fate", "overheal_to_damage_reduction_duration", 30),
            Talent("resonant_fate", "cooldown", 60), Talent("resonant_fate", "overheal_to_damage_reduction_incoming_damage_multiplier", 0.5));
    }

    [Theory]
    [InlineData(null, 1)]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Quickening_Gives_1_Proc_At_A_Chance_Of_0_25(int? procs, int held)
    {
        var (ctx, hero, enemy) = Fight([Quickening.TalentId], procs is { } amount ? [Talent("quickening", "procs_per_hit", amount)] : []);
        var rolls = new ForcedProcs(ctx.Outcomes, _ => true);
        ctx.Outcomes = rolls;
        hero.TimeShard.Execute(ctx, enemy);
        Assert.Equal(0.25, Assert.Single(rolls.ChancesOf(Quickening.ProcKey)));
        Assert.Equal(held, hero.Auras.GetStacks(Quickening.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Synchronicitys_Threshold_Is_0_5_Of_The_Tuned_Maximum_Chrona()
    {
        static void Check(double held, double raised, params EngineOverride[] lines)
        {
            var (ctx, hero, _) = Fight([Synchronicity.TalentId], lines);
            double Multiplier() => hero.AbilityDamageMultiplier(hero.TimeShard, ctx.CurrentTime);
            hero.GainResource(Aeona.Chrona, held, ctx);
            Assert.Equal(1.0, Multiplier(), 9);
            hero.GainResource(Aeona.Chrona, 1, ctx);
            Assert.Equal(raised, Multiplier(), 9);
        }
        Check(50, 1.15);
        Check(100, 1.15, OfAeona("max_resources", 200));
        Check(20, 1.5, Talent("synchronicity", "threshold", 0.2), Talent("synchronicity", "damage_multiplier", 1.5));
    }

    [Theory]
    [InlineData(null, 3)]
    [InlineData(5, 5)]
    [InlineData(1, 1)]
    public void Uchronia_Frees_A_Spender_After_3(int? threshold, int spenders)
    {
        var (ctx, hero, _) = Fight([Uchronia.TalentId], threshold is { } amount ? [Talent("uchronia", "resource_to_free_spender_resource_threshold", amount)] : []);
        for (var i = 0; i < spenders; i++)
        {
            Assert.False(hero.ChronaSpenderIsFree(ctx, spend: false));
            hero.RaiseChronaSpent(ctx, hero.Oblivion);
        }
        Assert.True(hero.ChronaSpenderIsFree(ctx, spend: false));
    }

    private static MonteCarloResult Sim(Hero hero, int enemies) =>
        new MonteCarloSimulator(() => hero, AplParser.ParseScript(EveryAbility)).Run(SimTime.FromSeconds(30), 1, enemies, degreeOfParallelism: 1,
            fight: new FightOptions { IncomingDamage = true, Deaths = false, StartingSpirit = 100, Party = Others });

    [Theory]
    [InlineData(1)]
    [InlineData(9)]
    public void The_Sweeps_Fight_Casts_Every_Ability_Of_Aeona(int enemies)
    {
        var hero = HeroImporter.Import(Build(EveryTalent), EngineOverrides.None);
        var cast = new HashSet<string>();
        var dealt = new HashSet<int>();
        hero.OnCastCompleted += (ability, _, _) => cast.Add(ability.Name);
        hero.OnDamageDealt += (in hit) => dealt.Add(hit.AbilityId);
        Sim(hero, enemies);
        Assert.Empty(hero.Abilities.OfType<AeonaAbility>().Select(ability => ability.Name).Except(cast));
        Assert.Contains(1002616, dealt);
        Assert.Contains(1002603, dealt);
        Assert.Contains(1002819, dealt);
        Assert.Contains(1002735, dealt);
        Assert.Contains(1003152, dealt);
    }

    [Theory]
    [MemberData(nameof(AeonaValueNames))]
    public void Each_Value_At_1_5_Times_Its_Default_Sims_A_Fight(string record, string slug)
    {
        var value = Assert.Single(AeonaValues, found => found.Record.Name == record && found.Slug == slug);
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
