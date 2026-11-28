using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Core.Heroes.Aeona.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// Aeona's resources, abilities, Stagger, talents and legendaries, each value as a number: an Aeona of 200 Intellect of gear,
/// no Expertise, Haste or crit rating, with a Helena tank and two DPS members at 10% health, heals scripted to no crit and
/// spread 1, damage with no spread.
/// </summary>
public class AeonaTests
{
    private static (SimulationContext Ctx, Aeona Hero, EnemyTarget Enemy) Fight(int[]? talents = null, int[]? legendaries = null)
    {
        var hero = (Aeona)HeroImporter.Import(new CharacterBuild
        {
            Hero = "Aeona", PrimaryStat = 200, Stamina = 500, Talents = (talents ?? []).ToList(), LegendaryItemIds = (legendaries ?? []).ToList(),
        });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([
            // Xavian: a Helena member's auras would scale the other members' hits (TankMemberEffect.AllyDamageTaken).
            new PartyMemberSpec("Tanky", Role.Tank, "Xavian", 600, 700),
            new PartyMemberSpec("Frosty", Role.Dps, "Rime", 500, 300),
            new PartyMemberSpec("Sparky", Role.Dps, "Ardeos", 500, 300)]);
        ctx.Outcomes = new ScriptedHeals(new NoDamageSpread(ctx.Outcomes)) { Outcome = new HealOutcome(false, 1.0) };
        var enemy = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 100_000_000);
        hero.CurrentTarget = enemy;
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        return (ctx, hero, enemy);
    }

    private static double Int(Aeona hero) => hero.PrimaryAttribute(SimTime.Zero);

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<(Ability? Ability, double Raw, PartyMember Member)> Heals(Aeona hero)
    {
        var heals = new List<(Ability?, double, PartyMember)>();
        hero.OnHealingDone += (done, ability, member, _) => heals.Add((ability, done.Raw, member));
        return heals;
    }

    private static List<(int Id, double Amount, bool Crit)> Hits(Aeona hero)
    {
        var hits = new List<(int, double, bool)>();
        hero.OnDamageDealt += (in DamageContext hit) => hits.Add((hit.AbilityId, hit.Amount, hit.IsCrit));
        return hits;
    }

    private static IncomingHit Hit(EnemyTarget enemy, double amount) =>
        new(enemy, 1, "Hit", amount, DamageSchool.Magic, TestFlags.NoRoll, false);

    [Fact]
    public void Aeona_Has_Her_Record_Mana_Chrona_And_Costs()
    {
        var (ctx, hero, _) = Fight();
        Assert.Equal(1440, Aeona.Mana.Max);
        Assert.Equal(100, Aeona.Chrona.Max);
        Assert.Equal(0, hero.ChronaHeld);
        // 1440 x 0.0005 / 0.1 in combat.
        Assert.Equal(7.2, hero.ManaRegen.PerSecond(ctx), 9);
        Assert.Equal(18, hero.TalentTreeSlots.Count);
        Assert.Equal(1, hero.TimeShard.ManaCost);
        Assert.Equal(67, hero.FlashRevision.ManaCost);
        Assert.Equal(49, hero.TemporalBarrage.ManaCost);
        Assert.Equal(79, hero.FleetingHour.ManaCost);
        Assert.Equal(30, hero.AmendFate.ChronaCost);
        Assert.Equal(30, hero.Oblivion.ChronaCost);
        Assert.Equal(50, hero.RestoreContinuity.ChronaCost);
        Assert.Equal(15.0, hero.TemporalBarrage.Cooldown.TotalSeconds);
        Assert.Equal(1.5, hero.FlashRevision.CastTime.TotalSeconds);
    }

    [Fact]
    public void Time_Shards_Damage_Heals_The_Member_With_The_Least_Health_For_All_Of_It()
    {
        var (ctx, hero, enemy) = Fight();
        var tank = ctx.Party[1];
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.5, ctx);
        tank.Health.Lose(tank.Health.Max * 0.4, ctx);
        var heals = Heals(hero);
        var hits = Hits(hero);

        hero.TimeShard.Execute(ctx, enemy);

        var hit = Assert.Single(hits, h => h.Id == TimeShard.AbilityId);
        // 2.28 x Intellect, x 1.1 (BalancingDamageAura), x 2 on a crit.
        Assert.Equal(2.28 * Int(hero) * 1.1 * (hit.Crit ? 2 : 1), hit.Amount, 6);
        var heal = Assert.Single(heals);
        Assert.Same(tank, heal.Member);
        Assert.Equal(hit.Amount, heal.Raw, 6);
        Assert.Equal(hit.Crit ? 9 : 6, hero.ChronaHeld);
    }

    [Fact]
    public void Oblivion_Heals_Every_Member_For_Half_Its_Damage()
    {
        var (ctx, hero, enemy) = Fight();
        hero.GainChrona(ctx, 30);
        var heals = Heals(hero);
        var hits = Hits(hero);

        hero.Oblivion.Execute(ctx, enemy);

        var hit = Assert.Single(hits, h => h.Id == Oblivion.AbilityId);
        Assert.Equal(7.896 * Int(hero) * 1.1 * (hit.Crit ? 2 : 1), hit.Amount, 6);
        Assert.Equal(4, heals.Count);
        Assert.All(heals, h => Assert.Equal(0.5 * hit.Amount, h.Raw, 6));
        Assert.Equal(0, hero.ChronaHeld);
    }

    [Fact]
    public void A_Hit_Staggers_30_Percent_And_The_Stagger_Ticks_Over_Five_Periods()
    {
        var (ctx, hero, enemy) = Fight();
        var member = ctx.Party[2];
        member.Health.Set(member.Health.Max, ctx);
        var ticks = new List<double>();
        hero.DeferredFate.Ticked += (_, m, amount) => { if (m == member) ticks.Add(amount); };

        var taken = ctx.DealDamageTo(member, Hit(enemy, 1000));

        // 300 of 1000 is staggered (counted as absorbed); the next tick is a whole period away, so 300 / 5 each.
        Assert.Equal(700, taken.Amount, 6);
        Assert.Equal(300, taken.Absorbed, 6);
        Assert.Equal(300, hero.DeferredFate.StaggerOf(member), 6);
        RunTo(ctx, 16);
        Assert.Equal([60, 60, 60, 60, 60], ticks.Select(t => Math.Round(t, 6)));
        Assert.Equal(member.Health.Max - 1000, member.Health.Current, 6);
    }

    [Fact]
    public void A_Part_Staggered_Half_A_Period_Before_A_Tick_Ticks_A_Half_First()
    {
        var (ctx, hero, enemy) = Fight();
        var member = ctx.Party[2];
        var ticks = new List<double>();
        hero.DeferredFate.Ticked += (_, m, amount) => { if (m == member) ticks.Add(amount); };
        RunTo(ctx, 1.5);

        ctx.DealDamageTo(member, Hit(enemy, 1000));
        RunTo(ctx, 16);

        // 300 / 4.5 = 66.667 a tick, the first a half of it.
        Assert.Equal([33.333333, 66.666667, 66.666667, 66.666667, 66.666667], ticks.Select(t => Math.Round(t, 6)));
    }

    [Fact]
    public void The_Stagger_Holds_60_Percent_Of_Max_Health_And_Empties_At_Death()
    {
        var (ctx, hero, enemy) = Fight();
        var member = ctx.Party[2];
        double max = member.Health.Max;
        var absorbed = new List<double>();

        // Three hits of 90% of max health, each with full health before it: 27% each staggered, the third past the cap.
        for (int i = 0; i < 3; i++)
        {
            member.Health.Set(member.Health.Max, ctx);
            absorbed.Add(ctx.DealDamageTo(member, Hit(enemy, 0.9 * max)).Absorbed);
        }

        Assert.All(absorbed, a => Assert.Equal(0.27 * max, a, 6));
        Assert.Equal(0.6 * max, hero.DeferredFate.StaggerOf(member), 6);
        ctx.Kill(member);
        Assert.Equal(0, hero.DeferredFate.StaggerOf(member));
    }

    [Fact]
    public void Amend_Fate_Cleanses_The_Stagger_And_Heals_Twice_The_Amount()
    {
        var (ctx, hero, enemy) = Fight();
        var self = ctx.HeroMember;
        self.Health.Set(self.Health.Max, ctx);
        ctx.DealDamageTo(self, Hit(enemy, 1000));
        hero.GainChrona(ctx, 30);
        hero.Resources.Consume(Aeona.Mana, 500);
        double mana = hero.ManaHeld;
        var heals = Heals(hero);

        hero.AmendFate.Execute(ctx, enemy);

        // Chronomatic Shell's x 0.9 leaves 900 of the hit, 270 staggered. 7.875 x Intellect is past the 270: all of it goes,
        // healed x 2.
        Assert.Equal(0, hero.DeferredFate.StaggerOf(self), 6);
        Assert.Equal(540, Assert.Single(heals).Raw, 6);
        // 0.32 x 1440 x 270 / max health.
        Assert.Equal(mana + 0.32 * 1440 * 270 / self.Health.Max, hero.ManaHeld, 6);
    }

    [Fact]
    public void Amend_Fate_Cleanses_0_9_To_1_1_Of_7_875_Intellect_Of_A_Large_Stagger()
    {
        var (ctx, hero, enemy) = Fight();
        var self = ctx.HeroMember;
        var cleansed = new List<double>();
        hero.AmendFate.Amended += (_, _, amount) => cleansed.Add(amount);
        for (int i = 0; i < 40; i++)
        {
            self.Health.Set(self.Health.Max, ctx);
            ctx.DealDamageTo(self, Hit(enemy, 20_000));
            hero.GainChrona(ctx, 30);
            hero.AmendFate.Execute(ctx, enemy);
        }

        Assert.All(cleansed, c => Assert.InRange(c, 0.9 * 7.875 * Int(hero) - 1e-6, 1.1 * 7.875 * Int(hero) + 1e-6));
        Assert.True(cleansed.Max() - cleansed.Min() > 0.1 * 7.875 * Int(hero));
    }

    [Fact]
    public void Restore_Continuity_Cleanses_Every_Member_And_Heals_275_Percent()
    {
        var (ctx, hero, enemy) = Fight();
        foreach (var m in ctx.Party) m.Health.Set(m.Health.Max, ctx);
        ctx.DealDamageTo(ctx.Party[2], Hit(enemy, 1000));
        ctx.DealDamageTo(ctx.Party[3], Hit(enemy, 2000));
        hero.GainChrona(ctx, 50);
        var heals = Heals(hero);

        hero.RestoreContinuity.Execute(ctx, enemy);

        Assert.Equal([825.0, 1650.0], heals.Select(h => Math.Round(h.Raw, 6)).Order());
    }

    [Fact]
    public void Flash_Revision_Heals_1454_Percent_And_Staggers_30_Percent_Of_It()
    {
        var (ctx, hero, enemy) = Fight();
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        var heals = Heals(hero);

        hero.FlashRevision.Execute(ctx, enemy);

        var heal = Assert.Single(heals);
        Assert.Equal(14.54 * Int(hero), heal.Raw, 6);
        Assert.Equal(0.3 * heal.Raw, hero.DeferredFate.StaggerOf(heal.Member), 6);
        Assert.Equal(1440 - 67, hero.ManaHeld, 6);
    }

    [Fact]
    public void Temporal_Barrage_Fires_Five_Bolts_A_Cast()
    {
        var (ctx, hero, enemy) = Fight();
        var hits = Hits(hero);

        ctx.BeginCast(hero, hero.TemporalBarrage, enemy);
        RunTo(ctx, 3);

        var bolts = hits.Where(h => h.Id == TemporalBarrage.AbilityId).ToList();
        Assert.Equal(5, bolts.Count);
        Assert.All(bolts, b => Assert.Equal(1.91 * Int(hero) * 1.1 * (b.Crit ? 2 : 1), b.Amount, 6));
    }

    [Fact]
    public void Temporal_Barrage_And_Twilight_Skybolt_Cast_On_A_Member_Heal_It()
    {
        var (ctx, hero, enemy) = Fight();
        var member = ctx.Party[1];
        var hits = Hits(hero);
        var heals = Heals(hero);
        var skybolt = new FellowshipSim.Core.Customization.WeaponAbilities.TwilightSkybolt(hero);

        ctx.BeginCast(hero, hero.TemporalBarrage, enemy, member: member);
        RunTo(ctx, 3);
        ctx.BeginCast(hero, skybolt, enemy, member: member);

        Assert.DoesNotContain(hits, h => h.Id is TemporalBarrage.AbilityId or 156);
        var bolts = heals.Where(h => h.Ability == hero.TemporalBarrage).ToList();
        Assert.Equal(5, bolts.Count);
        Assert.All(bolts, b => Assert.Same(member, b.Member));
        Assert.All(bolts, b => Assert.Equal(5.22 * Int(hero), b.Raw, 6));
        var bolt = Assert.Single(heals, h => h.Ability == skybolt);
        Assert.Same(member, bolt.Member);
        Assert.Equal(19.104 * Int(hero), bolt.Raw, 6);
    }

    [Fact]
    public void An_Echoes_Of_Ruin_Refresh_Carries_Over_The_Time_Left_Up_To_30_Percent_Of_21_Seconds()
    {
        var (ctx, hero, enemy) = Fight();
        var splinters = hero.EchoesOfRuin.Splinters;
        splinters.Apply(ctx, enemy);
        RunTo(ctx, 5);
        splinters.Apply(ctx, enemy);
        // 16 s left: 6.3 s of it carries over.
        Assert.Equal(27.3, splinters.Remaining(enemy, ctx), 6);
        RunTo(ctx, 28.3);
        splinters.Apply(ctx, enemy);
        // 4 s left: all of it.
        Assert.Equal(25.0, splinters.Remaining(enemy, ctx), 6);
    }

    [Fact]
    public void Entropys_Claim_Ticks_At_Application_And_Every_1_5_Seconds()
    {
        var (ctx, hero, enemy) = Fight();
        var times = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EntropysClaim.ErosionEffectId)) times.Add(ctx.CurrentTime.TotalSeconds);
        };

        hero.EntropysClaim.Execute(ctx, enemy);
        Assert.Equal([0.0], times);
        RunTo(ctx, 7);

        // The last tick lands in the server frame of the 6 s end.
        Assert.Equal([0.0, 1.5, 3.0, 4.5, 6.0], times.Select(t => Math.Round(t, 1)));
    }

    [Fact]
    public void Unfolding_Doom_Puts_Its_20_Percent_On_The_Enemy_After_Its_Hit()
    {
        var (ctx, hero, enemy) = Fight();
        var hits = Hits(hero);

        hero.UnfoldingDoom.Execute(ctx, enemy);
        hero.TimeShard.Execute(ctx, enemy);

        var doom = Assert.Single(hits, h => h.Id == UnfoldingDoom.AbilityId);
        Assert.Equal(3.6 * Int(hero) * 1.1 * (doom.Crit ? 2 : 1), doom.Amount, 6);
        var shard = Assert.Single(hits, h => h.Id == TimeShard.AbilityId);
        Assert.Equal(2.28 * Int(hero) * 1.1 * 1.2 * (shard.Crit ? 2 : 1), shard.Amount, 6);
        Assert.True(enemy.Auras.HasAura(UnfoldingDoom.Debuff, ctx.CurrentTime));
    }

    [Fact]
    public void Fleeting_Hour_Doubles_Cooldown_Recovery_At_150_Percent_And_Its_Cooldown_Waits_For_Its_End()
    {
        var (ctx, hero, enemy) = Fight();
        hero.FleetingHour.Execute(ctx, enemy);
        Assert.True(hero.FleetingHour.IsActive(ctx.CurrentTime));
        Assert.Equal(1.5, FleetingHour.Constants.AdditionalCooldownRecovery);
        Assert.True(hero.FleetingHour.IsReady(ctx.CurrentTime));
        RunTo(ctx, 15.1);
        Assert.False(hero.FleetingHour.IsReady(ctx.CurrentTime));
    }

    [Fact]
    public void Epoch_Break_Waives_Costs_And_Releases_Aeonas_Gathered_Healing_On_Each_Member()
    {
        var (ctx, hero, enemy) = Fight();
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        hero.GainResource(Hero.SpiritPoints, 100, ctx);
        hero.EpochBreak.Execute(ctx, enemy);
        double mana = hero.ManaHeld;
        var heals = Heals(hero);

        hero.FlashRevision.Execute(ctx, enemy);
        Assert.Equal(mana, hero.ManaHeld, 6);
        double gathered = heals[0].Raw;
        RunTo(ctx, 6.1);

        var released = heals.Where(h => h.Ability == hero.EpochBreak).ToList();
        Assert.Equal(4, released.Count);
        Assert.All(released, h => Assert.Equal(gathered, h.Raw, 6));
    }

    [Fact]
    public void Vestige_Of_Eternity_Raises_Each_Relay_By_10_Percent()
    {
        var (ctx, hero, enemy) = Fight([VestigeOfEternity.TalentId]);
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        var heals = Heals(hero);
        var hits = Hits(hero);

        hero.TimeShard.Execute(ctx, enemy);

        Assert.Equal(1.1 * hits.Single(h => h.Id == TimeShard.AbilityId).Amount, Assert.Single(heals).Raw, 6);
    }

    [Fact]
    public void Karmic_Dispersion_Makes_Entropys_Claim_Heal_Every_Member_For_Half()
    {
        var (ctx, hero, enemy) = Fight([KarmicDispersion.TalentId]);
        Assert.Equal(0.5, hero.EntropysClaim.MassRelayShare);
    }

    [Fact]
    public void Uchronia_Frees_The_Spender_After_Three_Stacks()
    {
        var (ctx, hero, enemy) = Fight([Uchronia.TalentId]);
        hero.GainChrona(ctx, 90);
        for (int i = 0; i < 3; i++) hero.Oblivion.Execute(ctx, enemy);
        Assert.Equal(3, hero.Auras.GetStacks(Uchronia.Buff, ctx.CurrentTime));
        hero.Oblivion.Execute(ctx, enemy);
        Assert.Equal(0, hero.ChronaHeld);
        Assert.Equal(0, hero.Auras.GetStacks(Uchronia.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Chrona_Tap_Returns_1_3_Percent_Of_Mana_A_Stack_At_Its_End()
    {
        var (ctx, hero, enemy) = Fight([ChronaTap.TalentId]);
        hero.GainChrona(ctx, 60);
        hero.Oblivion.Execute(ctx, enemy);
        hero.Oblivion.Execute(ctx, enemy);
        hero.Resources.Consume(Aeona.Mana, 500);
        double mana = hero.ManaHeld;
        RunTo(ctx, 9.05);
        // 2 stacks x 0.013 x 1440, with 9 s of regeneration at 7.2 a second.
        Assert.Equal(mana + 2 * 0.013 * 1440 + 9.0 * 7.2, hero.ManaHeld, 0);
    }

    [Fact]
    public void Continuum_Shift_Enhances_The_Next_Time_Shard_After_Unfolding_Doom()
    {
        var (ctx, hero, enemy) = Fight([ContinuumShift.TalentId]);
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        var hits = Hits(hero);
        var heals = Heals(hero);
        hero.UnfoldingDoom.Execute(ctx, enemy);
        Assert.Equal(3.0, hero.TimeShard.GetAdjustedCastTime(ctx.CurrentTime).TotalSeconds, 6);
        heals.Clear();

        hero.TimeShard.Execute(ctx, enemy);

        var shard = hits.Single(h => h.Id == TimeShard.AbilityId);
        Assert.Equal(2.28 * 10 * Int(hero) * 1.1 * 1.2 * (shard.Crit ? 2 : 1), shard.Amount, 6);
        Assert.Equal(4, heals.Count);
        Assert.False(hero.Auras.HasAura(ContinuumShift.Buff, ctx.CurrentTime));
    }

    [Fact]
    public void Oblivions_Embrace_Shields_A_Quarter_Of_Oblivions_Overhealing()
    {
        var (ctx, hero, enemy) = Fight([OblivionsEmbrace.TalentId]);
        foreach (var m in ctx.Party) m.Health.Set(m.Health.Max, ctx);
        hero.GainChrona(ctx, 30);
        var hits = Hits(hero);

        hero.Oblivion.Execute(ctx, enemy);

        double overheal = 0.5 * hits.Single(h => h.Id == Oblivion.AbilityId).Amount;
        var member = ctx.Party[2];
        var absorb = Assert.Single(member.Absorbs, a => a.EffectId == OblivionsEmbrace.AbsorbEffectId);
        Assert.Equal(Math.Min(0.25 * overheal, 0.15 * member.Health.Max), absorb.Amount, 6);
    }

    [Fact]
    public void Resonant_Fate_Gives_Amend_Fates_Member_12_Percent_Reduction_At_100_Stacks()
    {
        var (ctx, hero, enemy) = Fight([ResonantFate.TalentId]);
        var self = ctx.HeroMember;
        self.Health.Set(self.Health.Max, ctx);
        ctx.DealDamageTo(self, Hit(enemy, 1000));
        hero.Auras.Apply(ResonantFate.Stacks, ctx.CurrentTime, 100);
        hero.GainChrona(ctx, 30);

        hero.AmendFate.Execute(ctx, enemy);

        Assert.True(self.Actor.Auras.HasAura(ResonantFate.Reduction, ctx.CurrentTime));
        Assert.True(hero.Auras.HasAura(ResonantFate.Exhausted, ctx.CurrentTime));
        Assert.Equal(0.88, ResonantFate.Constants.OverhealToDamageReductionIncomingDamageMultiplier);
    }

    [Fact]
    public void Synchronicity_Raises_Damage_Above_Half_Chrona_By_15_Percent()
    {
        var (ctx, hero, enemy) = Fight([Synchronicity.TalentId]);
        var hits = Hits(hero);
        hero.GainChrona(ctx, 60);

        hero.TimeShard.Execute(ctx, enemy);

        var shard = hits.Single(h => h.Id == TimeShard.AbilityId);
        Assert.Equal(2.28 * Int(hero) * 1.1 * 1.15 * (shard.Crit ? 2 : 1), shard.Amount, 6);
    }

    [Fact]
    public void Echoes_Of_Divinity_Cleanses_2_5_Percent_Of_Max_Health_Each_Second_For_4_Seconds()
    {
        var (ctx, hero, enemy) = Fight([EchoesOfDivinity.TalentId]);
        var self = ctx.HeroMember;
        for (int i = 0; i < 3; i++)
        {
            self.Health.Set(self.Health.Max, ctx);
            ctx.DealDamageTo(self, Hit(enemy, 20_000));
        }
        hero.GainChrona(ctx, 30);
        hero.AmendFate.Execute(ctx, enemy);
        double after = hero.DeferredFate.StaggerOf(self);
        Assert.True(after > 0.2 * hero.Stats.MaxHealth);
        double ticked = 0;
        hero.DeferredFate.Ticked += (_, m, amount) => { if (m == self) ticked += amount; };

        RunTo(ctx, 5);

        // 4 cleanses of 0.025 x Aeona's max health, one a second; the Stagger's own ticks aside.
        Assert.Equal(4 * 0.025 * hero.Stats.MaxHealth, after - hero.DeferredFate.StaggerOf(self) - ticked, 6);
    }

    [Fact]
    public void Edge_Of_Ruin_Deals_A_Full_Echoes_Of_Ruin_At_Once_On_Each_Enemy_With_It()
    {
        var (ctx, hero, enemy) = Fight([EdgeOfRuin.TalentId]);
        hero.EchoesOfRuin.Splinters.Apply(ctx, enemy);
        var hits = Hits(hero);

        hero.FleetingHour.Execute(ctx, enemy);

        // 21 s / 3 s = 7 ticks of 0.562 x Intellect.
        var ruin = Assert.Single(hits, h => h.Id == LogIds.Effect(EdgeOfRuin.EffectId));
        Assert.Equal(7 * 0.562 * Int(hero) * 1.1 * (ruin.Crit ? 2 : 1), ruin.Amount, 6);
    }

    [Fact]
    public void Entropic_Burst_Follows_Entropys_Claim_With_0_41_Intellect_Every_1_5_Seconds_For_9_Seconds()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var hits = Hits(hero);

        hero.EntropysClaim.Execute(ctx, enemy);
        RunTo(ctx, 6.5);
        Assert.DoesNotContain(hits, h => h.Id == LogIds.Effect(EntropicBurst.EffectId));
        RunTo(ctx, 16);

        var burst = hits.Where(h => h.Id == LogIds.Effect(EntropicBurst.EffectId)).ToList();
        Assert.Equal(6, burst.Count);
        Assert.All(burst, b => Assert.Equal(0.41 * Int(hero) * 1.1 * (b.Crit ? 2 : 1), b.Amount, 6));
    }

    private static AeonaDot Burst(Aeona hero) => hero.Talents.OfType<EntropicBurst>().Single().Burst!;

    private static List<(double Time, double Amount, bool Crit)> BurstTicks(SimulationContext ctx, Aeona hero)
    {
        var ticks = new List<(double, double, bool)>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EntropicBurst.EffectId)) ticks.Add((ctx.CurrentTime.TotalSeconds, hit.Amount, hit.IsCrit));
        };
        return ticks;
    }

    // 0.41 x Intellect x 1.1 (BalancingDamageAura) per stack, x 2 on a crit.
    private static double BurstTick(Aeona hero, int stacks, bool crit, double scale = 1.0) =>
        0.41 * Int(hero) * 1.1 * stacks * scale * (crit ? 2 : 1);

    [Fact]
    public void Entropic_Burst_Gains_A_Stack_At_Each_Application_Up_To_10_And_Each_Tick_Is_Times_The_Stacks()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var burst = Burst(hero);
        var ticks = BurstTicks(ctx, hero);
        Assert.Equal(10, burst.MaxStacks);

        var counts = new List<int>();
        for (int k = 0; k < 12; k++)
        {
            RunTo(ctx, 0.5 * k);
            burst.Apply(ctx, enemy);
            counts.Add(burst.StacksOn(enemy, ctx));
        }
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 10, 10], counts);
        Assert.Equal(10, enemy.Auras.GetStacks(burst.Debuff, ctx.CurrentTime));
        // Each application, 0.5 s after the one before, restarts the 1.5 s period: the first tick is 1.5 s after the last, at 7 s.
        Assert.Empty(ticks);

        RunTo(ctx, 7.1);
        Assert.Equal([7.0], ticks.Select(t => Math.Round(t.Time, 2)));
        Assert.All(ticks, t => Assert.Equal(BurstTick(hero, 10, t.Crit), t.Amount, 6));
    }

    [Fact]
    public void Entropic_Burst_Restarts_Its_Period_And_Its_9_Seconds_At_Each_Application()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var burst = Burst(hero);
        var ticks = BurstTicks(ctx, hero);

        burst.Apply(ctx, enemy);
        RunTo(ctx, 1.0);
        burst.Apply(ctx, enemy);
        // 9 s from the second application, none of the first's 8 s left added.
        Assert.Equal(9.0, burst.Remaining(enemy, ctx), 6);
        RunTo(ctx, 12);

        // One full period after the second application, then every 1.5 s to its 9 s end at 10 s; no tick at 1.5 s.
        Assert.Equal([2.5, 4.0, 5.5, 7.0, 8.5, 10.0], ticks.Select(t => Math.Round(t.Time, 2)));
        Assert.All(ticks, t => Assert.Equal(BurstTick(hero, 2, t.Crit), t.Amount, 6));
        Assert.Equal(0, burst.StacksOn(enemy, ctx));
        Assert.False(enemy.Auras.HasAura(burst.Debuff, ctx.CurrentTime));
    }

    [Fact]
    public void Entropic_Burst_Takes_The_Damage_Scale_And_Falloff_Of_Its_Latest_Application_For_Every_Stack()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var burst = Burst(hero);
        var ticks = BurstTicks(ctx, hero);
        var halved = AuraDef.Effect("Test Weakness", 9902, 60, 1, StatModifier.More(StatType.DamageScale, 0.5));

        burst.Apply(ctx, enemy);
        RunTo(ctx, 0.5);
        hero.Auras.Apply(halved, ctx.CurrentTime);
        RunTo(ctx, 1.6);
        // The tick at 1.5 s has the DamageScale of the application at 0 s.
        Assert.Equal(BurstTick(hero, 1, ticks[0].Crit), ticks[0].Amount, 6);

        burst.Apply(ctx, enemy, multiplier: 0.8);
        RunTo(ctx, 2.0);
        hero.Auras.Remove(halved, ctx.CurrentTime);
        RunTo(ctx, 4.7);
        // Both stacks at 3.1 and 4.6 s: the DamageScale of 0.5 and the falloff of 0.8 of the application at 1.6 s.
        Assert.Equal([1.5, 3.1, 4.6], ticks.Select(t => Math.Round(t.Time, 2)));
        Assert.All(ticks.Skip(1), t => Assert.Equal(BurstTick(hero, 2, t.Crit, 0.5 * 0.8), t.Amount, 6));
    }

    [Fact]
    public void Entropic_Burst_Takes_The_Expertise_And_Crit_Chance_Of_Its_Latest_Application()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var burst = Burst(hero);
        var ticks = new List<(double Amount, bool Crit, double CritChance)>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EntropicBurst.EffectId)) ticks.Add((hit.Amount, hit.IsCrit, hit.CritChance));
        };
        var sharper = AuraDef.Effect("Test Sharpness", 9903, 60, 1,
            StatModifier.Add(StatType.Expertise, 0.5), StatModifier.Add(StatType.CritChance, 0.3));
        double crit = hero.CritChance(SimTime.Zero);

        burst.Apply(ctx, enemy);
        RunTo(ctx, 0.5);
        hero.Auras.Apply(sharper, ctx.CurrentTime);
        RunTo(ctx, 1.6);
        // The tick at 1.5 s has the application's Expertise of 0 and crit chance.
        var first = Assert.Single(ticks);
        Assert.Equal(crit, first.CritChance, 9);
        Assert.Equal(BurstTick(hero, 1, first.Crit), first.Amount, 6);

        burst.Apply(ctx, enemy);
        RunTo(ctx, 3.2);
        // The application at 1.6 s took the buff: both stacks x 1.5 (Expertise), and 0.3 more crit chance.
        var second = ticks[1];
        Assert.Equal(crit + 0.3, second.CritChance, 9);
        Assert.Equal(BurstTick(hero, 2, second.Crit, 1.5), second.Amount, 6);
    }

    [Fact]
    public void Entropys_Claim_Erupts_At_Its_Targets_Death_On_The_Other_Enemies()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId]);
        var other = ctx.AddEnemy(2, 1, "Other", maxHealth: 100_000_000);
        var burst = Burst(hero);

        hero.EntropysClaim.Execute(ctx, enemy);
        RunTo(ctx, 2.0);
        Assert.False(burst.IsOn(other, ctx));
        ctx.RemoveEnemy(enemy, defeated: true, died: true);

        Assert.Equal(1, burst.StacksOn(other, ctx));
        Assert.False(burst.IsOn(enemy, ctx));
        Assert.False(hero.EntropysClaim.Erosion.IsOn(enemy, ctx));
    }

    [Fact]
    public void Two_Claims_On_One_Enemy_Tick_And_Erupt_Each_On_Their_Own()
    {
        var (ctx, hero, enemy) = Fight([EntropicBurst.TalentId], [MassEntropy.LegsItemId]);
        var claim = hero.EntropysClaim;
        var burst = Burst(hero);
        var times = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EntropysClaim.ErosionEffectId)) times.Add(ctx.CurrentTime.TotalSeconds);
        };

        claim.Execute(ctx, enemy);
        RunTo(ctx, 1.0);
        claim.Execute(ctx, enemy);
        Assert.Equal(2, claim.Erosion.InstancesOn(enemy, ctx));
        Assert.Equal(8.0, claim.Erosion.Remaining(enemy, ctx), 6);
        RunTo(ctx, 8.5);
        // The first ends at 8 s and erupts; the second runs on.
        Assert.Equal(1, burst.StacksOn(enemy, ctx));
        Assert.True(claim.Erosion.IsOn(enemy, ctx));
        RunTo(ctx, 9.5);
        Assert.Equal(2, burst.StacksOn(enemy, ctx));
        Assert.False(claim.Erosion.IsOn(enemy, ctx));

        // Each 8 s: a tick at application, then every 1.5 s, the last in the frame of the end.
        Assert.Equal([0.0, 1.0, 1.5, 2.5, 3.0, 4.0, 4.5, 5.5, 6.0, 7.0, 7.5, 8.0, 8.5, 9.0], times.Select(t => Math.Round(t, 1)));
    }

    [Fact]
    public void Erasure_Ticks_A_Twentieth_Of_Oblivions_Hit_Every_2_Seconds_For_8_Seconds_From_The_Last_Hit()
    {
        var (ctx, hero, enemy) = Fight([Erasure.TalentId]);
        var hits = Hits(hero);
        var times = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == Erasure.DamageLogId) times.Add(ctx.CurrentTime.TotalSeconds);
        };
        hero.GainChrona(ctx, 60);

        hero.Oblivion.Execute(ctx, enemy);
        double first = hits.Single(h => h.Id == Oblivion.AbilityId).Amount;
        RunTo(ctx, 3);
        hero.Oblivion.Execute(ctx, enemy);
        double second = hits.Last(h => h.Id == Oblivion.AbilityId).Amount;
        RunTo(ctx, 12);

        var ticks = hits.Where(h => h.Id == Erasure.DamageLogId).Select(h => h.Amount).ToList();
        // 0.2 x the hit over 8 s / 2 s = 4 ticks. The second hit at 3 s: 5 s left, 1 s to the next tick, so 2 whole periods and
        // 1 more for the share of 0 after it; over 4 + (7 mod 2) / 2 ticks. On the clock of the first, to 8 s after it.
        double refreshed = (3 * 0.05 * first + 0.2 * second) / 4.5;
        Assert.Equal([2.0, 4.0, 6.0, 8.0, 10.0, 11.0], times.Select(t => Math.Round(t, 1)));
        Assert.Equal(0.05 * first, ticks[0], 6);
        Assert.All(ticks.Skip(1).Take(4), t => Assert.Equal(refreshed, t, 6));
        Assert.Equal(0.5 * refreshed, ticks[5], 6);
    }

    [Theory]
    // 3ZFzwxmn4JaYqR12 fight 1, enemy 13.1: the tick before, the hit, the seconds to the end and to the next tick, the log's tick after.
    [InlineData(263, 13477, 4.403, 0.876, 751)]
    [InlineData(751, 14760, 4.995, 0.070, 1118)]
    [InlineData(1118, 13922, 6.195, 0.403, 1489)]
    [InlineData(1489, 15374, 7.128, 0.602, 2002)]
    [InlineData(2002, 12612, 5.462, 0.233, 1998)]
    public void Erasure_Recalculates_Its_Tick_As_The_Log_Shows(double tick, double hit, double secondsLeft, double periodLeft, double logged)
    {
        double refreshed = Erasure.RefreshedTick(tick, 0.2 * hit, secondsLeft, periodLeft, 0.0);
        Assert.InRange(refreshed / logged, 0.998, 1.002);
    }

    [Fact]
    public void Hastening_Doom_Gives_20_Percent_Haste_While_Unfolding_Doom_Lasts()
    {
        var (ctx, hero, enemy) = Fight([HasteningDoom.TalentId]);
        double before = hero.GetHaste(ctx.CurrentTime);

        hero.UnfoldingDoom.Execute(ctx, enemy);

        Assert.Equal(before + 0.2, hero.GetHaste(ctx.CurrentTime), 9);
        RunTo(ctx, 20.1);
        Assert.Equal(before, hero.GetHaste(ctx.CurrentTime), 9);
    }

    [Fact]
    public void Kind_Rewind_Takes_2_Seconds_Off_Temporal_Barrage_For_A_Time_Shard_On_Echoes_Of_Ruin()
    {
        var (ctx, hero, enemy) = Fight([KindRewind.TalentId]);
        hero.TemporalBarrage.TriggerCooldown(ctx);
        double full = hero.GetCooldownRemains(hero.TemporalBarrage.Name, ctx.CurrentTime);

        hero.TimeShard.Execute(ctx, enemy);
        Assert.Equal(full, hero.GetCooldownRemains(hero.TemporalBarrage.Name, ctx.CurrentTime), 6);
        hero.EchoesOfRuin.Splinters.Apply(ctx, enemy);
        hero.TimeShard.Execute(ctx, enemy);

        Assert.Equal(full - 2.0, hero.GetCooldownRemains(hero.TemporalBarrage.Name, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Paradoxical_Twist_Raises_Barrage_1_8_Times_And_Strikes_Two_More_Enemies_At_Half_During_Fleeting_Hour()
    {
        var (ctx, hero, enemy) = Fight([ParadoxicalTwist.TalentId]);
        var second = ctx.AddEnemy(2, 1, "Second", maxHealth: 100_000_000);
        var third = ctx.AddEnemy(3, 1, "Third", maxHealth: 100_000_000);
        var targets = new List<(EnemyTarget Target, double Amount, bool Crit)>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == TemporalBarrage.AbilityId) targets.Add((hit.Target!, hit.Amount, hit.IsCrit));
        };
        hero.FleetingHour.Execute(ctx, enemy);

        hero.TemporalBarrage.Execute(ctx, enemy);

        double bolt = 1.91 * Int(hero) * 1.1;
        var primary = Assert.Single(targets, t => t.Target == enemy);
        Assert.Equal(1.8 * bolt * (primary.Crit ? 2 : 1), primary.Amount, 6);
        var cleave = targets.Where(t => t.Target != enemy).ToList();
        Assert.Equal([second, third], cleave.Select(t => t.Target).OrderBy(t => t.Id));
        Assert.All(cleave, c => Assert.Equal(0.5 * bolt * (c.Crit ? 2 : 1), c.Amount, 6));
    }

    [Fact]
    public void Quickening_Makes_The_Next_Flash_Revision_Free_Instant_And_Free_Of_Stagger()
    {
        var (ctx, hero, enemy) = Fight([Quickening.TalentId]);
        var self = ctx.HeroMember;
        self.Health.Set(self.Health.Max * 0.1, ctx);
        hero.Auras.Apply(Quickening.Buff, ctx.CurrentTime);
        double mana = hero.ManaHeld;

        Assert.Equal(SimTime.Zero, hero.FlashRevision.GetAdjustedCastTime(ctx.CurrentTime));
        hero.FlashRevision.Execute(ctx, enemy);

        Assert.Equal(mana, hero.ManaHeld, 6);
        Assert.Equal(0, hero.DeferredFate.StaggerOf(self), 6);
        Assert.Equal(0, hero.Auras.GetStacks(Quickening.Buff, ctx.CurrentTime));
        Assert.Equal(1.5, hero.FlashRevision.GetAdjustedCastTime(ctx.CurrentTime).TotalSeconds, 6);
    }

    [Fact]
    public void Quickening_Procs_On_A_Quarter_Of_Time_Shards()
    {
        var (ctx, hero, enemy) = Fight([Quickening.TalentId]);
        int procs = 0;
        for (int i = 0; i < 4000; i++)
        {
            hero.Auras.Remove(Quickening.Buff, ctx.CurrentTime);
            hero.TimeShard.Execute(ctx, enemy);
            if (hero.Auras.GetStacks(Quickening.Buff, ctx.CurrentTime) > 0) procs++;
        }
        Assert.InRange(procs / 4000.0, 0.22, 0.28);
    }

    [Fact]
    public void Surging_Chrona_Adds_30_Chrona_With_Fleeting_Hour()
    {
        var (ctx, hero, enemy) = Fight([SurgingChrona.TalentId]);
        hero.FleetingHour.Execute(ctx, enemy);
        Assert.Equal(30, hero.ChronaHeld);
    }

    [Fact]
    public void Temporal_Shift_Extends_Fleeting_Hour_0_3_Seconds_A_Bolt_And_Else_Shortens_Its_Cooldown()
    {
        var (ctx, hero, enemy) = Fight([TemporalShift.TalentId]);
        hero.FleetingHour.Execute(ctx, enemy);
        var buff = hero.Auras.Get(FleetingHour.Buff, ctx.CurrentTime)!;
        double end = buff.ExpiresAt.TotalSeconds;

        ctx.BeginCast(hero, hero.TemporalBarrage, enemy);
        RunTo(ctx, 3);

        // 5 bolts.
        Assert.Equal(end + 5 * 0.3, buff.ExpiresAt.TotalSeconds, 6);
        RunTo(ctx, 20);
        double cooldown = hero.GetCooldownRemains(hero.FleetingHour.Name, ctx.CurrentTime);
        hero.ReduceCooldown(hero.TemporalBarrage.Name, SimTime.FromSeconds(60), ctx.CurrentTime);
        ctx.BeginCast(hero, hero.TemporalBarrage, enemy);
        RunTo(ctx, 20.001);
        Assert.Equal(cooldown - 0.001 - 0.3, hero.GetCooldownRemains(hero.FleetingHour.Name, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Karmic_Dispersion_Makes_Each_Entropys_Claim_Tick_Heal_Every_Member_For_Half()
    {
        var (ctx, hero, enemy) = Fight([KarmicDispersion.TalentId]);
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        var hits = Hits(hero);
        var heals = Heals(hero);

        hero.EntropysClaim.Execute(ctx, enemy);

        var tick = Assert.Single(hits, h => h.Id == LogIds.Effect(EntropysClaim.ErosionEffectId));
        Assert.Equal(4, heals.Count);
        Assert.Equal(ctx.Party.ToHashSet(), heals.Select(h => h.Member).ToHashSet());
        Assert.All(heals, h => Assert.Equal(0.5 * tick.Amount, h.Raw, 6));
    }

    [Fact]
    public void Every_Talent_In_Aeonas_Tree_Is_Modeled()
    {
        var hero = new Aeona();
        foreach (var slot in hero.TalentTreeSlots) Assert.NotNull(Catalog.CreateTalent(slot.TalentId));
        var (_, all, _) = Fight(hero.TalentTreeSlots.Select(s => s.TalentId).ToArray());
        Assert.DoesNotContain(all.UnmodeledFeatures, f => f.StartsWith("Talent"));
    }

    [Fact]
    public void Chrono_Trigger_Shortens_Unfolding_Doom_And_Adds_Time_Shard_Crit()
    {
        var (ctx, hero, enemy) = Fight(legendaries: [ChronoTrigger.ChestItemId]);
        Assert.Single(hero.Legendaries);
        Assert.Equal(30.0, hero.UnfoldingDoom.Cooldown.TotalSeconds, 3);
        Assert.Equal(15.0, hero.UnfoldingDoom.DebuffDurationSeconds);
        Assert.Equal(0.66667 * 94, hero.UnfoldingDoom.ManaCostAt(ctx.CurrentTime), 6);
        enemy.Auras.Apply(UnfoldingDoom.Debuff, ctx.CurrentTime);
        Assert.Equal(1.0, hero.TimeShard.ExtraCritChance(enemy, ctx.CurrentTime));
    }

    [Fact]
    public void Chrono_Trigger_Rates_Every_Running_Echoes_Of_Ruin_At_0_8_Of_Its_Period_While_Unfolding_Doom_Lasts()
    {
        var (ctx, hero, enemy) = Fight(legendaries: [ChronoTrigger.ChestItemId]);
        var other = ctx.AddEnemy(2, 1, "Other", maxHealth: 100_000_000);
        var times = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EchoesOfRuin.SplintersEffectId)) times.Add(ctx.CurrentTime.TotalSeconds);
        };
        hero.EchoesOfRuin.Splinters.Apply(ctx, other);
        RunTo(ctx, 1);

        hero.UnfoldingDoom.Execute(ctx, enemy);
        RunTo(ctx, 22);

        // 2 s of the 3 s period left at 1 s: 2/3 of 2.4 s. Then 2.4 s apart to the debuff's end at 16 s, with 1 s of a 2.4 s
        // period to go: 1/2.4 of 3 s. The last tick is the partial one in the server frame of the 21 s end.
        Assert.Equal([2.6, 5.0, 7.4, 9.8, 12.2, 14.6, 17.25, 20.25, 21.02], times.Select(t => Math.Round(t, 2)));
    }

    [Fact]
    public void Lonesome_Song_Makes_Oblivions_Converging_Timelines_Triple()
    {
        var (ctx, hero, enemy) = Fight(legendaries: [LonesomeSong.HeadItemId]);
        hero.GainChrona(ctx, 30);
        hero.Oblivion.Execute(ctx, enemy);
        Assert.True(hero.Auras.HasAura(LonesomeSong.Buff, ctx.CurrentTime));
        Assert.False(hero.Auras.HasAura(ConvergingTimelines.Buff, ctx.CurrentTime));
        Assert.Equal(3.0, LonesomeSong.Constants.SelfBuffCooldownRecoveryMultiplier);
    }

    [Fact]
    public void Mass_Entropy_Gives_Entropys_Claim_Two_Charges_And_Two_Seconds()
    {
        var (ctx, hero, enemy) = Fight(legendaries: [MassEntropy.LegsItemId]);
        Assert.Equal(2, hero.EntropysClaim.MaxCharges);
        var times = new List<double>();
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.AbilityId == LogIds.Effect(EntropysClaim.ErosionEffectId)) times.Add(ctx.CurrentTime.TotalSeconds);
        };

        hero.EntropysClaim.Execute(ctx, enemy);
        Assert.True(hero.EntropysClaim.IsReady(ctx.CurrentTime));
        Assert.Equal(8.0, hero.EntropysClaim.Erosion.Remaining(enemy, ctx), 6);
        RunTo(ctx, 9);

        // 8 s: a tick at application, then every 1.5 s, the last in the frame of the end.
        Assert.Equal([0.0, 1.5, 3.0, 4.5, 6.0, 7.5, 8.0], times.Select(t => Math.Round(t, 1)));
    }
}
