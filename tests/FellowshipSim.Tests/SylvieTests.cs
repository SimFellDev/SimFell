using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Talents;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// Sylvie's abilities, talents and legendaries, each value as a number: a Sylvie of 300 Intellect (100 and 200 of gear), no
/// Expertise, Haste or crit rating, with a Helena tank and two DPS members, heals scripted to no crit and spread 1.
/// </summary>
public class SylvieTests
{
    // Game data: Fluttercall: Heal 1.815, Restore Life 3.556 and 0.91, Life Petal 5.899, Prickly Vine 0.759, Nettlebolt 2.244,
    // Shroomsplosion 3.9477 x Intellect; Embrace x1.5 Flutterfly Healing and x0.8 Mana.
    private const double Int = 300;

    private static (SimulationContext Ctx, Sylvie Hero, ScriptedHeals Script) Fight(params int[] talents) => Fight(talents, []);

    private static (SimulationContext Ctx, Sylvie Hero, ScriptedHeals Script) Fight(int[] talents, int[] legendaries)
    {
        var hero = (Sylvie)HeroImporter.Import(new CharacterBuild
        {
            Hero = "Sylvie", PrimaryStat = 200, Stamina = 500, Talents = talents.ToList(), LegendaryItemIds = legendaries.ToList(),
        });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([
            new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 700),
            new PartyMemberSpec("Leafy", Role.Dps, "Rime", 500, 300),
            new PartyMemberSpec("Sparky", Role.Dps, "Ardeos", 500, 300)]);
        var script = new ScriptedHeals(ctx.Outcomes) { Outcome = new HealOutcome(false, 1.0) };
        ctx.Outcomes = script;
        ctx.AddEnemy(1, 1, "Enemy");
        hero.CurrentTarget = ctx.ActiveEnemies[0];
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        foreach (var m in ctx.Party) m.Health.Lose(m.Health.Max * 0.9, ctx);
        return (ctx, hero, script);
    }

    private static void RunTo(SimulationContext ctx, double seconds)
    {
        ctx.Schedule(SimTime.FromSeconds(seconds) - ctx.CurrentTime, _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(seconds));
    }

    private static List<(int Id, double Raw, PartyMember Member, double Time)> Heals(Sylvie hero)
    {
        var heals = new List<(int, double, PartyMember, double)>();
        hero.OnHealingDone += (done, ability, member, ctx) => heals.Add((((ScriptedHeals)ctx.Outcomes).Requests[^1].AbilityId, done.Raw, member, ctx.CurrentTime.TotalSeconds));
        return heals;
    }

    [Fact]
    public void Sylvie_Has_Her_Record_And_Mana()
    {
        var (ctx, hero, _) = Fight();
        Assert.Equal(Int, hero.PrimaryAttribute(SimTime.Zero));
        Assert.Equal(1440, Sylvie.Mana.Max);
        // 1440 x 0.0005 / 0.1 in combat.
        Assert.Equal(7.2, hero.ManaRegeneration.PerSecond(ctx), 9);
        Assert.True(hero.Auras.HasAura(FluttercallProtect.Embrace, SimTime.Zero));
        // Every cost x0.8 with the Blue Flutterfly on Sylvie: 39 x 0.8, 61 x 0.8, 79 x 0.8.
        Assert.Equal(31.2, hero.FluttercallHeal.ManaCostNow(SimTime.Zero), 9);
        Assert.Equal(48.8, hero.RestoreLife.ManaCostNow(SimTime.Zero), 9);
        Assert.Equal(63.2, hero.LifePetal.ManaCostNow(SimTime.Zero), 9);
        Assert.Equal(4, Sylvie.PinkFlutterflies);
        Assert.Equal(18, Sylvie.TalentTree.Length);
    }

    [Fact]
    public void Fluttercall_Heal_Ticks_Every_3_Seconds_Until_Called_Away()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        var tank = ctx.Party[1];
        hero.FluttercallHeal.Assign(ctx, tank);
        RunTo(ctx, 30.1);
        var ticks = heals.Where(h => h.Id == 1001445).ToList();
        // 1.815 x 300 x 1.5 = 816.75, at 3, 6, ... 30 s.
        Assert.Equal(10, ticks.Count);
        Assert.All(ticks, t => Assert.Equal(816.75, t.Raw, 6));
        Assert.Equal(3.0, ticks[0].Time, 3);
    }

    [Fact]
    public void Flutterswift_Ticks_Twice_As_Fast_For_12_Seconds_And_Synchronized_Fluttering_Sends_Four()
    {
        var (ctx, hero, _) = Fight(Flutterswift.TalentId, SynchronizedFluttering.TalentId);
        var heals = Heals(hero);
        // Overcharged: 39 x 2 x 0.8.
        Assert.Equal(62.4, hero.FluttercallHeal.ManaCostNow(SimTime.Zero), 9);
        hero.FluttercallHeal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(4, hero.FluttercallHeal.AssignedCount);
        RunTo(ctx, 18.1);
        // Each member: 1.5 s ticks for 12 s (8), then 3 s (at 15 and 18).
        var times = string.Join(" ", heals.Where(h => h.Member == ctx.Party[1] && h.Id == 1001445).Select(h => h.Time.ToString("F2")));
        Assert.All(ctx.Party, m => Assert.True(10 == heals.Count(h => h.Member == m && h.Id == 1001445), times));
    }

    [Fact]
    public void Restore_Life_Heals_After_2_Seconds_And_Over_15_Seconds()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 20);
        var direct = Assert.Single(heals, h => h.Id == 1061);
        // 3.556 x 300 x 1.5 at 2 s; 0.91 x 300 x 1.5 = 409.5 each 1.5 s, 10 ticks.
        Assert.Equal(1600.2, direct.Raw, 6);
        Assert.Equal(2.0, direct.Time, 3);
        var hot = heals.Where(h => h.Id == 1001448).ToList();
        Assert.Equal(10, hot.Count);
        Assert.Equal(409.5, hot[0].Raw, 6);
    }

    [Fact]
    public void Restore_Life_Beckons_Two_Pink_Flutterflies_Idle_Ones_First()
    {
        var (ctx, hero, _) = Fight();
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[2]);
        // Two idle: no Fluttercall: Heal stops.
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(2, hero.FluttercallHeal.AssignedCount);
        // After the 2 s wait the two are idle again.
        RunTo(ctx, 2.1);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[0]);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[3]);
        Assert.Equal(4, hero.FluttercallHeal.AssignedCount);
        // None idle: two stop healing; within that wait the next cast takes the last two.
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(2, hero.FluttercallHeal.AssignedCount);
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0, hero.FluttercallHeal.AssignedCount);
        Assert.All(ctx.Party, m => Assert.False(m.Actor.Auras.HasAura(FluttercallHeal.Assigned, ctx.CurrentTime)));
    }

    [Fact]
    public void Trailing_Restoration_And_Verdant_Restoration_Change_Restore_Life()
    {
        var (ctx, hero, _) = Fight(TrailingRestoration.TalentId, VerdantRestoration.TalentId);
        Assert.Equal(24, hero.RestoreLife.HotSeconds);
        Assert.Equal(0.5, hero.RestoreLife.DirectCritChance);
        var heals = Heals(hero);
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 30);
        Assert.Equal(16, heals.Count(h => h.Id == 1001448));
    }

    [Fact]
    public void Life_Petal_Wanes_Linearly_To_0_32_And_Leaves_Two_Boomshrooms()
    {
        var (ctx, hero, _) = Fight();
        var heals = Heals(hero);
        hero.LifePetal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 17);
        var ticks = heals.Where(h => h.Id == 1072).ToList();
        Assert.Equal(7, ticks.Count);
        // 5.899 x 300 x (1 - 0.68 x 2/14) at 2 s; x 0.32 at 14 s.
        Assert.Equal(5.899 * 300 * (1 - 0.68 * 2 / 14.0), ticks[0].Raw, 6);
        Assert.Equal(5.899 * 300 * 0.32, ticks[^1].Raw, 6);
        // The wane reads at least 0.01 of the lifetime: 1 - 0.68 x 0.01.
        Assert.Equal(0.9932, LifePetal.Wane(0), 9);
        Assert.Equal(2, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
        // Each tick heals the member of the least health share: all at 10%, the first in party order.
        Assert.All(ticks, t => Assert.True(t.Member.IsHero || t.Member.Health.Share > 0));
    }

    [Fact]
    public void Heart_Bloom_Pulses_Its_Store_Of_Flutterfly_Healing()
    {
        var (ctx, hero, _) = Fight(FlowerPower.TalentId);
        var heals = Heals(hero);
        Assert.Equal(0.08, hero.HeartBloom.StoreScalar);
        hero.HeartBloom.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        RunTo(ctx, 16.1);
        var pulses = heals.Where(h => h.Id == 1075).ToList();
        Assert.NotEmpty(pulses);
        // At 4 s: one tick of 816.75 stored at 0.08 = 65.34 for each member healed.
        Assert.All(pulses.Where(p => Math.Abs(p.Time - 4) < 0.01), p => Assert.Equal(65.34, p.Raw, 6));
        Assert.Equal(4, hero.Garden.MatureBoomshrooms(SimTime.FromSeconds(17.6)));
    }

    [Fact]
    public void Prickly_Vine_Throws_From_1_6_Seconds_And_Raises_Flutterfly_Healing()
    {
        var (ctx, hero, _) = Fight();
        double damage = 0;
        int throws = 0;
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == 1001440) { damage = hit.Amount; throws++; } };
        hero.PricklyVine.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        // 1 + 0.03 a vine.
        Assert.Equal(1.5 * 1.03, hero.FlutterflyHealing(ctx.Party[1], ctx.CurrentTime), 9);
        // Ten throws, at 1.6 to 28.6 s; the vine withers 28 s after its first throw, at 29.6 s.
        RunTo(ctx, 29.5);
        Assert.Equal(10, throws);
        Assert.Equal(1, hero.Garden.UncommandedVines(ctx.CurrentTime));
        // Withering from 29.6 s, the vine counts for Flutterfly Healing to its destroy at 31.6 s.
        RunTo(ctx, 31.5);
        Assert.Equal(0, hero.Garden.UncommandedVines(ctx.CurrentTime));
        Assert.Equal(1.5 * 1.03, hero.FlutterflyHealing(ctx.Party[1], ctx.CurrentTime), 9);
        Assert.Equal(0, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
        RunTo(ctx, 35);
        Assert.Equal(10, throws);
        Assert.True(damage > 0);
        Assert.Equal(1, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Fact]
    public void Enfeebling_Rootsap_Stops_A_Vines_Throws_And_It_Withers_Once_At_The_End_Of_The_Cast()
    {
        var (ctx, hero, _) = Fight(NurturedHaven.TalentId);
        int throws = 0;
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == 1001440) throws++; };
        hero.SafeHaven.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.PricklyVine.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 5);
        hero.Abilities.OfType<EnfeeblingRootsap>().Single().Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.True(ctx.ActiveEnemies[0].Auras.HasAura(EnfeeblingRootsap.Debuff, ctx.CurrentTime));
        // The vine is alive and commanded through the 10 s cast.
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(0, hero.Garden.UncommandedVines(ctx.CurrentTime));
        RunTo(ctx, 14.99);
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        RunTo(ctx, 15.01);
        // Throws at 1.6 and 4.6 s alone; the wither at 15 s takes 1 s off Safe Haven's 120 s.
        Assert.Equal(2, throws);
        Assert.Equal(0, hero.Garden.UncommandedVines(ctx.CurrentTime));
        Assert.Equal(120 - 15.01 - 1, hero.GetCooldownRemains(hero.SafeHaven.Name, ctx.CurrentTime), 6);
        // Destroyed 2 s after the wither, at 17 s; its Boomshroom matures 1.5 s after the destroy.
        RunTo(ctx, 16.99);
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        RunTo(ctx, 17.01);
        Assert.Equal(0, hero.Garden.Vines(ctx.CurrentTime));
        RunTo(ctx, 18.49);
        Assert.Equal(0, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
        RunTo(ctx, 30);
        Assert.Equal(2, throws);
        Assert.Equal(1, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
        Assert.Equal(120 - 30 - 1, hero.GetCooldownRemains(hero.SafeHaven.Name, ctx.CurrentTime), 6);
    }

    [Fact]
    public void A_Vine_Commanded_Late_Lives_Past_27_Seconds_To_The_End_Of_The_Cast()
    {
        var (ctx, hero, _) = Fight();
        hero.PricklyVine.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 20);
        hero.Abilities.OfType<EnfeeblingRootsap>().Single().Execute(ctx, ctx.ActiveEnemies[0]);
        // The wither at 30 s, the destroy at 32 s and its Boomshroom mature at 33.5 s.
        RunTo(ctx, 31.99);
        Assert.Equal(1, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(0, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
        RunTo(ctx, 33.6);
        Assert.Equal(0, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(1, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Fact]
    public void Nettlebolt_Gives_Back_Its_Mana_And_Cuts_Life_Petal()
    {
        var (ctx, hero, _) = Fight(NaturalKnowledge.TalentId);
        var crits = new List<bool>();
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == 1076) crits.Add(hit.IsCrit); };
        // Both charges spent: the first comes back in 60 s.
        hero.LifePetal.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.LifePetal.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(60, hero.GetCooldownRemains(hero.LifePetal.Name, ctx.CurrentTime), 9);
        double mana = hero.ManaHeld;
        hero.Nettlebolt.Execute(ctx, ctx.ActiveEnemies[0]);
        // Cost 5 x 0.8 back, and 1% of 1440 (Natural Knowledge).
        Assert.Equal(mana + 14.4, hero.ManaHeld, 6);
        // Petal Germination: 1.5 s off a hit, 3 s off a crit.
        Assert.Equal(60 - (crits[0] ? 3 : 1.5), hero.GetCooldownRemains(hero.LifePetal.Name, ctx.CurrentTime), 9);
        double remains = hero.GetCooldownRemains(hero.LifePetal.Name, ctx.CurrentTime);
        hero.Nettlebolt.CritChanceBonus = 1.0;
        hero.Nettlebolt.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.True(crits[1]);
        Assert.Equal(remains - 3, hero.GetCooldownRemains(hero.LifePetal.Name, ctx.CurrentTime), 9);
    }

    [Fact]
    public void Nettle_To_The_Petal_Gives_Each_Nettlebolt_Hit_A_Life_Petal_Tick()
    {
        var (ctx, hero, _) = Fight(NettleToThePetal.TalentId);
        var heals = Heals(hero);
        hero.LifePetal.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 1);
        hero.Nettlebolt.Execute(ctx, ctx.ActiveEnemies[0]);
        // One full tick at the wane of 1 s, before the petal's first tick at 2 s: 5.899 x 300 x (1 - 0.68 / 14).
        var tick = Assert.Single(heals, h => h.Id == 1072);
        Assert.Equal(1.0, tick.Time, 9);
        Assert.Equal(5.899 * 300 * (1 - 0.68 / 14.0), tick.Raw, 6);
    }

    [Fact]
    public void Nurtured_Haven_Takes_1_2_And_3_Seconds_Off_Safe_Haven_As_A_Vine_A_Petal_And_A_Bloom_Wither()
    {
        var (ctx, hero, _) = Fight(NurturedHaven.TalentId);
        hero.SafeHaven.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.LifePetal.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.HeartBloom.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.PricklyVine.Execute(ctx, ctx.ActiveEnemies[0]);
        // The petal withers at 14.5 s, the bloom at 16 s and the vine at 29.6 s, each once.
        RunTo(ctx, 15);
        Assert.Equal(120 - 15 - 2, hero.GetCooldownRemains(hero.SafeHaven.Name, ctx.CurrentTime), 6);
        RunTo(ctx, 20);
        Assert.Equal(120 - 20 - 2 - 3, hero.GetCooldownRemains(hero.SafeHaven.Name, ctx.CurrentTime), 6);
        RunTo(ctx, 40);
        Assert.Equal(120 - 40 - 2 - 3 - 1, hero.GetCooldownRemains(hero.SafeHaven.Name, ctx.CurrentTime), 6);
    }

    [Fact]
    public void Bloomin_Boomshrooms_Heals_For_The_First_5_Boomshrooms_Of_A_Cast()
    {
        var (ctx, hero, _) = Fight(BloominBoomshrooms.TalentId);
        var heals = Heals(hero);
        int hits = 0;
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == 1001474) hits++; };
        hero.Shroomsplosion.Bud(ctx, 7);
        RunTo(ctx, 1.6);
        hero.Shroomsplosion.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 2.5);
        // Seven explosions, and 2.31 x 300 on a member for each of the first five.
        Assert.Equal(7, hits);
        var shroomHeals = heals.Where(h => h.Id == 1002241).ToList();
        Assert.Equal(5, shroomHeals.Count);
        Assert.All(shroomHeals, h => Assert.Equal(693, h.Raw, 6));
    }

    [Fact]
    public void Shroomsplosion_Sends_Every_Mature_Boomshroom()
    {
        var (ctx, hero, _) = Fight();
        hero.Shroomsplosion.Bud(ctx, 3);
        Assert.False(hero.Shroomsplosion.CanCast(ctx));
        RunTo(ctx, 1.6);
        Assert.Equal(3, hero.Auras.GetStacks(Shroomsplosion.Mature, ctx.CurrentTime));
        int hits = 0;
        hero.OnDamageDealt += (in DamageContext hit) => { if (hit.AbilityId == 1001474) hits++; };
        hero.Shroomsplosion.Execute(ctx, ctx.ActiveEnemies[0]);
        RunTo(ctx, 2);
        Assert.Equal(3, hits);
        Assert.Equal(0, hero.Garden.MatureBoomshrooms(ctx.CurrentTime));
    }

    [Fact]
    public void Safe_Haven_Gives_40_Percent_Healing_Taken_And_Natural_Protector_Shields()
    {
        var (ctx, hero, _) = Fight(NaturalProtector.TalentId);
        hero.SafeHaven.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.All(ctx.Party, m => Assert.Equal(1.4, ctx.MemberStat(m, StatType.IncomingHealMultiplier), 9));
        // 17.55 x 300 for 18 s on the members drawn (3 on average).
        var shields = ctx.Party.SelectMany(m => m.Absorbs).Where(a => a.EffectId == NaturalProtector.AbsorbEffectId).ToList();
        Assert.NotEmpty(shields);
        Assert.All(shields, a => Assert.Equal(5265, a.Amount, 6));
        hero.IronleafWard.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0.8, ctx.MemberStat(ctx.HeroMember, StatType.IncomingDamageMultiplier), 9);
    }

    [Fact]
    public void Jubilee_Evens_The_Partys_Health_Share()
    {
        var (ctx, _, _) = Fight();
        ctx.Party[1].Health.Restore(ctx.Party[1].Health.Max, ctx);
        double current = ctx.Party.Sum(m => m.Health.Current), max = ctx.Party.Sum(m => m.Health.Max);
        FluttercallJubilee.Even(ctx);
        Assert.All(ctx.Party, m => Assert.Equal(current / max, m.Health.Share, 9));
    }

    [Fact]
    public void Symbiosis_Shimmering_Wings_And_Every_Other_Flutter_Take_Effect()
    {
        var (ctx, hero, _) = Fight(Symbiosis.TalentId, ShimmeringWings.TalentId, EveryOtherFlutter.TalentId);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[2]);
        // 1 + 0.12 a member with a Pink Flutterfly.
        Assert.Equal(1.24, hero.PricklyVine.ThrowMultipliers.Aggregate(1.0, (f, m) => f * m(ctx)), 9);
        // Restore Life's two Pink Flutterflies are Occupied through the wait, then idle: they add nothing.
        hero.RestoreLife.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(1.24, hero.PricklyVine.ThrowMultipliers.Aggregate(1.0, (f, m) => f * m(ctx)), 9);
        RunTo(ctx, 10);
        Assert.Equal(1.24, hero.PricklyVine.ThrowMultipliers.Aggregate(1.0, (f, m) => f * m(ctx)), 9);
        Assert.Equal(1.0, hero.FluttercallHeal.HealMultipliers[0](ctx.Party[1], ctx.CurrentTime));
        hero.Auras.Apply(EveryOtherFlutter.Buff, ctx.CurrentTime);
        // 61 x 0.8 x 0.75.
        Assert.Equal(36.6, hero.RestoreLife.ManaCostNow(ctx.CurrentTime), 9);
    }

    [Fact]
    public void In_Bloom_Saving_Grace_Sprouting_Nettles_Bluey_And_Rowdy_Rootsap_Bind()
    {
        var (ctx, hero, _) = Fight(InBloom.TalentId, SavingGrace.TalentId, SproutingNettles.TalentId, BlueysGambit.TalentId,
            RowdyRootsap.TalentId);
        Assert.Equal(1.5, hero.HeartBloom.PulseFactor(3));
        Assert.Equal(1.0, hero.HeartBloom.PulseFactor(4));
        Assert.Equal(0.2, hero.Nettlebolt.CritChanceBonus, 9);
        // Saving Grace: x2 on a member with its buff, at 50% health or below.
        ctx.Party[1].Actor.Auras.Apply(SavingGrace.Buff, ctx.CurrentTime);
        Assert.Equal(2.0, hero.FluttercallHeal.HealMultipliers[0](ctx.Party[1], ctx.CurrentTime), 9);
        Assert.Equal(0.5, SavingGrace.Constants.HealthPercentToTrigger, 9);
        Assert.Equal(0.5, RowdyRootsap.Debuff.Modifiers[0].Value, 9);
        Assert.Equal(0.95, BlueysGambit.OnSylvie.Modifiers[0].Value, 9);
    }

    [Fact]
    public void Unyielding_Bloom_Turns_Half_The_Pulses_Overheal_Into_An_Absorb()
    {
        var (ctx, hero, _) = Fight([FlowerPower.TalentId], [UnyieldingBloom.ChestItemId]);
        foreach (var m in ctx.Party) m.Health.Restore(m.Health.Max, ctx);
        hero.HeartBloom.Execute(ctx, ctx.ActiveEnemies[0]);
        hero.FluttercallHeal.Assign(ctx, ctx.Party[1]);
        var heals = Heals(hero);
        var overheal = new Dictionary<PartyMember, double>();
        hero.HeartBloom.PulseHealed += (_, member, done) => overheal[member] = done.Overheal;
        RunTo(ctx, 4.01);
        // At 4 s each healed member is at full health: half the pulse's overheal times (1 + Expertise), 0.08 of the 3 s tick,
        // cap 10 x 300.
        Assert.NotEmpty(overheal);
        double tick = Assert.Single(heals, h => h.Id == 1001445).Raw;
        double expertise = 1.0 + hero.Expertise(ctx.CurrentTime);
        foreach (var (member, over) in overheal)
        {
            var absorb = Assert.Single(member.Absorbs, a => a.EffectId == UnyieldingBloom.AbsorbEffectId);
            Assert.Equal(0.5 * over * expertise * ctx.MemberStat(member, StatType.IncomingAbsorptionMultiplier), absorb.Amount, 6);
            Assert.Equal(0.08 * tick * ctx.MemberStat(member, StatType.IncomingHealMultiplier), over, 6);
        }
    }

    [Fact]
    public void Unrelenting_Thicket_And_Dryads_Haven_Take_Effect()
    {
        var (ctx, hero, _) = Fight([], [UnrelentingThicket.HeadItemId, DryadsHaven.LegsItemId]);
        Assert.Equal(2, hero.IronleafWard.MaxCharges);
        hero.IronleafWard.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(4, hero.Garden.Vines(ctx.CurrentTime));
        Assert.Equal(0.3, hero.LifePetal.CritChanceBonus, 9);
        hero.SafeHaven.Execute(ctx, ctx.ActiveEnemies[0]);
        Assert.Equal(0.1, ctx.MemberStat(ctx.Party[1], StatType.PhysicalDamageReduction), 9);
        RunTo(ctx, 15.1);
        Assert.Equal(1, hero.LifePetal.Alive);
    }
}
