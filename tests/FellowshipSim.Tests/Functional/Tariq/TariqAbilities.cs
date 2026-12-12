using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqAbilities
{
    private readonly record struct SpinDamage(double Physical, double Lightning);

    [Theory]
    [InlineData("Wild Swing")]
    [InlineData("Face Breaker")]
    [InlineData("Heavy Strike")]
    [InlineData("Skull Crusher")]
    [InlineData("Hammer Storm")]
    [InlineData("Culling Strike")]
    public void Each_Ability_Deals_Damage(string ability)
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast(ability);

        Assert.True(fight.Damage(ability).First().Value > 0);
    }

    [Fact]
    public void Chain_Lightning_Deals_Damage()
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();

        Assert.True(fight.Damage<ChainLightning>().First().Value > 0);
    }

    [Fact]
    public void Leap_Smash_Has_40_Percent_Crit_Chance_Of_Its_Own()
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast<LeapSmash>(crit: false);
        fight.Wait(0.5);

        Assert.Equal(0.4, fight.Damage<LeapSmash>().Single().CritChance, 1e-9);
    }

    [Fact]
    public void Wild_Swing_Cannot_Crit_And_Is_Increased_By_Crit_Chance()
    {
        var noCritScenario = StepFights.Tariq().WithoutDamageSpread();

        noCritScenario.Cast<WildSwing>();
        var noCritSwingDamage = noCritScenario.Damage<WildSwing>().First().Value;

        var critScenario = StepFights.Tariq(crit: 0.3).WithoutDamageSpread();

        critScenario.Cast<WildSwing>();
        var critSwingDamage = critScenario.Damage<WildSwing>().First().Value;

        AssertRatio(1.3, critSwingDamage / noCritSwingDamage);
    }

    [Fact]
    public void Wild_Swing_Gets_Nothing_From_Crit_Damage()
    {
        double WildSwingDamage(double gemPower)
        {
            var fight = StepFights.Tariq(crit: 0.3, gemPower: new() { [GemColor.Amethyst] = gemPower }).WithoutDamageSpread();
            fight.Cast<WildSwing>();
            return fight.Damage<WildSwing>().First().Value;
        }

        var expectedDamage = WildSwingDamage(1499);
        var actualDamage = WildSwingDamage(1500);

        AssertRatio(expectedDamage, actualDamage);
    }

    [Fact]
    public void Wild_Swing_Hits_Every_Enemy_Near()
    {
        var fight = StepFights.Tariq(enemies: 3).WithoutDamageSpread();

        fight.Cast<WildSwing>();
        var hits = fight.Damage<WildSwing>();

        using var check = new Checks(fight);
        check.Equal(3, hits.Count);
        check.Equal(3, hits.Select(h => h.Target).Distinct().Count());
        foreach (var hit in hits) check.Equal(hits[0].Value, hit.Value, 1e-6, what: "a hit's damage against the first's");
    }

    [Fact]
    public void Wild_Swing_Falls_Off_Beyond_5_Enemies()
    {
        double FirstHit(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Cast<WildSwing>();
            return fight.Damage<WildSwing>()[0].Value;
        }

        AssertRatio(Math.Sqrt(5.0 / 10), FirstHit(10) / FirstHit(5));
    }

    [Fact]
    public void Wild_Swing_Cannot_Miss_Or_Be_Dodged_And_Gives_3_Fury()
    {
        var fight = StepFights.Tariq(enemies: 2);
        fight.ForceProcs(_ => true);

        fight.Cast<WildSwing>();

        using var check = new Checks(fight);
        foreach (var hit in fight.Damage<WildSwing>()) check.True(hit.Value > 0, "a hit's damage");
        check.Equal(3, fight.Amount(Tariq.Fury));
    }

    [Fact]
    public void Face_Breaker_Deals_Half_Its_Damage_To_Enemies_Near_The_Target_Without_Crit_Of_Its_Own()
    {
        var fight = StepFights.Tariq(enemies: 3, crit: 0.5).WithoutDamageSpread();

        fight.Cast<FaceBreaker>();
        var hits = fight.Damage<FaceBreaker>();
        var target = hits.Single(h => h.Target == fight.Enemy.Name);
        var splashes = hits.Where(h => h.Target != fight.Enemy.Name).ToList();

        using var check = new Checks(fight);
        check.Equal(3, hits.Count);
        check.Equal(2, splashes.Count);
        foreach (var splash in splashes)
        {
            check.Ratio(0.5, splash.Value / target.Value, what: "a splash over the target's hit");
            check.Equal(0.0, splash.CritChance, what: "a splash's crit chance");
        }
    }

    [Fact]
    public void Face_Breaker_Splash_Falls_Off_Beyond_12_Enemies()
    {
        double Splash(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Cast<FaceBreaker>();
            return fight.Damage<FaceBreaker>().First(h => h.Target != fight.Enemy.Name).Value;
        }

        AssertRatio(Math.Sqrt(12.0 / 16), Splash(17) / Splash(13));
    }

    [Fact]
    public void Heavy_Strike_Cleaves_The_Enemies_Near_The_Target()
    {
        var fight = StepFights.Tariq(enemies: 3).WithoutDamageSpread();

        fight.Cast<HeavyStrike>();
        var target = fight.Ticks(HeavyStrike.TargetEffectId);
        var cleave = fight.Ticks(HeavyStrike.CleaveEffectId);

        using var check = new Checks(fight);
        check.Equal(1, target.Count);
        check.True(target[0].Target == fight.Enemy.Name, "the hit is on the target");
        check.Equal(2, cleave.Count);
        check.False(cleave.Any(h => h.Target == fight.Enemy.Name), "no cleave hit on the target");
        foreach (var hit in cleave) check.True(hit.Value > 0, "a cleave hit deals damage");
    }

    [Fact]
    public void Heavy_Strike_Cleave_Falls_Off_Beyond_8_Enemies()
    {
        double Cleave(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Cast<HeavyStrike>();
            return fight.Ticks(HeavyStrike.CleaveEffectId)[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Cleave(13) / Cleave(9));
    }

    [Fact]
    public void Skull_Crusher_Hits_Only_Its_Target()
    {
        var fight = StepFights.Tariq(enemies: 3);
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast<SkullCrusher>();
        var hits = fight.Damage<SkullCrusher>();

        using var check = new Checks(fight);
        check.Equal(1, hits.Count);
        check.True(hits[0].Target == fight.Enemy.Name, "the hit is on the target");
    }

    [Fact]
    public void Hammer_Storm_Spins_3_Times_Each_35_Percent_Stronger_Than_The_One_Before()
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast<HammerStorm>();
        fight.Wait(1.5);
        var spins = fight.Damage<HammerStorm>();

        using var check = new Checks(fight);
        check.Equal(3, spins.Count);
        check.Ratio(1.35, spins[1].Value / spins[0].Value);
        check.Ratio(1.35 * 1.35, spins[2].Value / spins[0].Value);
    }

    [Fact]
    public void Hammer_Storm_Hits_Every_Enemy_On_Each_Spin()
    {
        var fight = StepFights.Tariq(enemies: 4);
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);

        fight.Cast<HammerStorm>();
        fight.Wait(1.5);
        var hits = fight.Damage<HammerStorm>();

        using var check = new Checks(fight);
        check.Equal(12, hits.Count);
        foreach (var spin in hits.Chunk(4)) check.Equal(4, spin.Select(h => h.Target).Distinct().Count(), what: "enemies hit by a spin");
    }

    [Fact]
    public void Hammer_Storm_Falls_Off_Beyond_12_Enemies()
    {
        double FirstSpinHit(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Set(Tariq.Fury, 100);
            fight.SetHealth(0.2);
            fight.Cast<HammerStorm>();
            return fight.Damage<HammerStorm>()[0].Value;
        }

        AssertRatio(Math.Sqrt(12.0 / 16), FirstSpinHit(16) / FirstSpinHit(12));
    }

    [Fact]
    public void Culling_Strike_Needs_An_Enemy_At_30_Percent_Health_Or_Less()
    {
        var fight = StepFights.Tariq();

        using var check = new Checks(fight);
        fight.SetHealth(0.31);
        check.False(fight.TryCast<CullingStrike>().Succeeded);

        fight.SetHealth(0.29);
        check.True(fight.TryCast<CullingStrike>().Succeeded);
    }

    [Theory]
    [InlineData(0, 1.0)]
    [InlineData(5, 3.0)]
    [InlineData(10, 5.0)]
    [InlineData(50, 5.0)]
    public void Culling_Strike_Deals_40_Percent_More_Per_Fury_Spent_Up_To_10(double fury, double times)
    {
        double Hit(double furyGiven)
        {
            var fight = StepFights.Tariq().WithoutDamageSpread();
            fight.SetHealth(0.2);
            fight.Set(Tariq.Fury, furyGiven);
            fight.Cast<CullingStrike>();
            return fight.Damage<CullingStrike>().First().Value;
        }

        AssertRatio(times, Hit(fury) / Hit(0));
    }

    [Fact]
    public void Chain_Lightning_Needs_Thunder_Call()
    {
        var fight = StepFights.Tariq();

        using var check = new Checks(fight);
        check.False(fight.TryCast<ChainLightning>().Succeeded);

        fight.Cast<ThunderCall>();
        check.True(fight.TryCast<ChainLightning>().Succeeded);
    }

    [Fact]
    public void Chain_Lightning_Hits_The_Target_First_Then_Enemies_It_Has_Not_Hit()
    {
        var threeEnemyScenario = StepFights.Tariq(enemies: 3);

        threeEnemyScenario.Cast<ThunderCall>();
        threeEnemyScenario.Cast<ChainLightning>();
        var threeEnemyHits = threeEnemyScenario.Damage<ChainLightning>();

        var oneEnemyScenario = StepFights.Tariq();

        oneEnemyScenario.Cast<ThunderCall>();
        oneEnemyScenario.Cast<ChainLightning>();
        var oneEnemyHits = oneEnemyScenario.Damage<ChainLightning>();

        using var check = new Checks();
        check.True(threeEnemyHits[0].Target == threeEnemyScenario.Enemy.Name, "the first hit is on the target");
        check.Equal(3, threeEnemyHits.Take(3).Select(h => h.Target).Distinct().Count());
        foreach (var hit in oneEnemyHits) check.True(hit.Target == oneEnemyScenario.Enemy.Name, "a hit on the single enemy");
    }

    [Fact]
    public void Chain_Lightning_Hits_A_Lone_Enemy_6_Times()
    {
        var fight = StepFights.Tariq();

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();

        var hits = fight.Damage<ChainLightning>();
        using var check = new Checks(fight);
        check.Equal(6, hits.Count);
        foreach (var hit in hits) check.True(hit.Target == fight.Enemy.Name, "a hit on the single enemy");
    }

    [Fact]
    public void Leap_Smash_Hits_Every_Enemy_Near_The_Target()
    {
        var fight = StepFights.Tariq(enemies: 3);

        fight.Cast<LeapSmash>();
        fight.Wait(0.5);

        Assert.Equal(3, fight.Damage<LeapSmash>().Select(h => h.Target).Distinct().Count());
    }

    [Fact]
    public void Leap_Smash_Falls_Off_Beyond_8_Enemies()
    {
        double Hit(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Cast<LeapSmash>(crit: false);
            fight.Wait(0.5);
            return fight.Damage<LeapSmash>()[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Hit(12) / Hit(8));
    }

    [Fact]
    public void Thunder_Call_Lasts_21_Seconds()
    {
        var fight = StepFights.Tariq();

        fight.Cast<ThunderCall>();
        var end = fight.CompletedAt("Thunder Call") + 21;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(ThunderCall.Buff));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(ThunderCall.Buff));
    }

    [Fact]
    public void Skull_Crusher_Adds_A_Thunder_Bolt_With_Thunder_Call()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);
        plainScenario.SetHealth(0.2);

        plainScenario.Cast<SkullCrusher>();

        var thunderScenario = StepFights.Tariq().WithoutDamageSpread();
        thunderScenario.Set(Tariq.Fury, 100);
        thunderScenario.SetHealth(0.2);

        thunderScenario.Cast<ThunderCall>();
        thunderScenario.Cast<SkullCrusher>();
        var bolts = thunderScenario.Damage("Thunder Call: Skull Crusher");

        using var check = new Checks();
        check.Equal(0, plainScenario.Damage("Thunder Call: Skull Crusher").Count);
        check.Equal(1, bolts.Count);
        check.True(bolts[0].Target == thunderScenario.Enemy.Name, "the bolt is on the target");
        check.True(bolts[0].Value > 0, "the bolt deals damage");
    }

    [Fact]
    public void Heavy_Strike_Adds_Lightning_On_Every_Enemy_With_Thunder_Call()
    {
        var plainScenario = StepFights.Tariq(enemies: 3).WithoutDamageSpread();

        plainScenario.Cast<HeavyStrike>();

        var thunderScenario = StepFights.Tariq(enemies: 3).WithoutDamageSpread();

        thunderScenario.Cast<ThunderCall>();
        thunderScenario.Cast<HeavyStrike>();
        var bolts = thunderScenario.Damage("Thunder Call: Heavy Strike");

        using var check = new Checks();
        check.Equal(0, plainScenario.Damage("Thunder Call: Heavy Strike").Count);
        check.Equal(3, bolts.Select(h => h.Target).Distinct().Count());
        foreach (var bolt in bolts) check.True(bolt.Value > 0, "the lightning deals damage");
    }

    [Fact]
    public void Hammer_Storm_Adds_Lightning_On_Each_Spin_With_Thunder_Call()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);
        plainScenario.SetHealth(0.2);

        plainScenario.Cast<HammerStorm>();
        plainScenario.Wait(1.5);

        var thunderScenario = StepFights.Tariq().WithoutDamageSpread();
        thunderScenario.Set(Tariq.Fury, 100);
        thunderScenario.SetHealth(0.2);

        thunderScenario.Cast<ThunderCall>();
        thunderScenario.Cast<HammerStorm>();
        thunderScenario.Wait(1.5);
        var bolts = thunderScenario.Damage("Thunder Call: Hammer Storm");

        using var check = new Checks();
        check.Equal(0, plainScenario.Damage("Thunder Call: Hammer Storm").Count);
        check.Equal(3, bolts.Count);
        foreach (var bolt in bolts) check.True(bolt.Value > 0, "the lightning deals damage");
    }

    [Fact]
    public void Heavy_Strike_Hits_The_Target_Then_The_Others_Then_The_Lightning()
    {
        var fight = StepFights.Tariq(enemies: 3);

        fight.Cast<ThunderCall>();

        fight.Cast<HeavyStrike>();

        Assert.Equal(
            [
                LogIds.Effect(HeavyStrike.TargetEffectId),
                LogIds.Effect(HeavyStrike.CleaveEffectId), LogIds.Effect(HeavyStrike.CleaveEffectId),
                LogIds.Effect(HeavyStrike.LightningEffectId), LogIds.Effect(HeavyStrike.LightningEffectId), LogIds.Effect(HeavyStrike.LightningEffectId),
            ],
            fight.AllDamage().Select(hit => hit.AbilityId));
    }

    [Fact]
    public void Hammer_Storm_Spin_Hits_Every_Enemy_With_Physical_Then_Every_Enemy_With_Lightning()
    {
        var fight = StepFights.Tariq(enemies: 2);
        fight.Set(Tariq.Fury, 100);

        fight.Cast<ThunderCall>();

        fight.Cast<HammerStorm>();

        Assert.Equal(["Hammer Storm", "Hammer Storm", "Thunder Call: Hammer Storm", "Thunder Call: Hammer Storm"],
            fight.AllDamage().Take(4).Select(hit => hit.Name));
    }

    [Fact]
    public void Hammer_Storm_Lightning_Falls_Off_Beyond_15_Enemies()
    {
        SpinDamage FirstSpin(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Set(Tariq.Fury, 100);
            fight.Cast<ThunderCall>();
            fight.Cast<HammerStorm>();
            return new SpinDamage(fight.Damage<HammerStorm>()[0].Value, fight.Damage("Thunder Call: Hammer Storm")[0].Value);
        }

        var sixteenEnemySpin = FirstSpin(16);

        using var check = new Checks();
        check.Ratio(Math.Sqrt(12.0 / 16), sixteenEnemySpin.Physical / FirstSpin(12).Physical);
        check.Ratio(Math.Sqrt(15.0 / 16), sixteenEnemySpin.Lightning / FirstSpin(15).Lightning);
    }

    [Fact]
    public void Skull_Crusher_Thunder_Bolt_Strikes_The_Cast_Target()
    {
        var fight = StepFights.Tariq(enemies: 2);
        fight.Set(Tariq.Fury, 100);
        var second = fight.Enemies()[1];

        fight.Cast<ThunderCall>();

        fight.Cast<SkullCrusher>(target: second);

        using var check = new Checks(fight);
        check.True(fight.Damage("Thunder Call: Skull Crusher").Single().Target == second.Name, "the bolt is on the second enemy");
        check.True(fight.Damage<SkullCrusher>().Single().Target == second.Name, "the physical hit is on the second enemy");
    }

    [Fact]
    public void Focused_Wrath_Adds_10_Percent_Damage_To_The_Next_Two_Casts()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);

        plainScenario.Cast<SkullCrusher>();
        var plainCrusherDamage = plainScenario.Damage<SkullCrusher>().First().Value;

        var wrathScenario = StepFights.Tariq().WithoutDamageSpread();
        wrathScenario.Set(Tariq.Fury, 100);

        wrathScenario.Cast<FocusedWrath>();

        wrathScenario.Cast<SkullCrusher>();
        wrathScenario.Cast<SkullCrusher>();
        wrathScenario.Cast<SkullCrusher>();
        var hits = wrathScenario.Damage<SkullCrusher>();

        using var check = new Checks();
        check.Ratio(1.1, hits[0].Value / plainCrusherDamage);
        check.Ratio(1.1, hits[1].Value / plainCrusherDamage);
        check.Ratio(1.0, hits[2].Value / plainCrusherDamage);
    }

    [Fact]
    public void Focused_Wrath_Boosts_Every_Spin_Of_One_Hammer_Storm_And_Uses_One_Stack()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);

        plainScenario.Cast<ThunderCall>();
        plainScenario.Cast<HammerStorm>();
        plainScenario.Wait(1.5);
        var plainSpins = plainScenario.Damage<HammerStorm>();
        var plainLightning = plainScenario.Damage("Thunder Call: Hammer Storm");

        var wrathScenario = StepFights.Tariq().WithoutDamageSpread();
        wrathScenario.Set(Tariq.Fury, 100);

        wrathScenario.Cast<ThunderCall>();
        wrathScenario.Cast<FocusedWrath>();
        wrathScenario.Cast<HammerStorm>();
        wrathScenario.Wait(1.5);
        var wrathSpins = wrathScenario.Damage<HammerStorm>();
        var wrathLightning = wrathScenario.Damage("Thunder Call: Hammer Storm");

        using var check = new Checks(wrathScenario);
        check.Equal(1, wrathScenario.Stacks(FocusedWrath.Buff));
        for (var i = 0; i < 3; i++)
        {
            check.Ratio(1.1, wrathSpins[i].Value / plainSpins[i].Value, what: $"spin {i + 1} over the plain one");
            check.Ratio(1.1, wrathLightning[i].Value / plainLightning[i].Value, what: $"spin {i + 1}'s lightning over the plain one");
        }
    }

    [Fact]
    public void Focused_Wrath_Boosts_The_Skull_Crusher_Thunder_Bolt_Too()
    {
        double Bolt(bool wrath)
        {
            var fight = StepFights.Tariq().WithoutDamageSpread();
            fight.Set(Tariq.Fury, 100);
            fight.Cast<ThunderCall>();
            if (wrath) fight.Cast<FocusedWrath>();
            fight.Cast<SkullCrusher>();
            return fight.Damage("Thunder Call: Skull Crusher").Single().Value;
        }

        AssertRatio(1.1, Bolt(wrath: true) / Bolt(wrath: false));
    }

    [Fact]
    public void Focused_Wrath_Holds_3_Stacks_At_Most()
    {
        var fight = StepFights.Tariq(talents: [MouthForWar.TalentId]);

        fight.Cast<FocusedWrath>();

        fight.Cast<LeapSmash>();
        fight.Wait(0.5);
        Assert.Equal(3, fight.Stacks(FocusedWrath.Buff));

        fight.ResetCooldown<LeapSmash>();
        fight.Cast<LeapSmash>();
        fight.Wait(0.5);
        Assert.Equal(3, fight.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void Raging_Tempest_Leaps_And_Falls_Off_Beyond_5_Enemies()
    {
        StepEvent Leap(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Set(Hero.SpiritPoints, 100);
            fight.Cast<RagingTempest>();
            fight.Wait(0.5);
            return fight.Damage<RagingTempest>().First();
        }

        Assert.Equal(5, StepFightsEnemiesHit(5));
        AssertRatio(Math.Sqrt(5.0 / 10), Leap(10).Value / Leap(5).Value);

        int StepFightsEnemiesHit(int enemies)
        {
            var fight = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            fight.Set(Hero.SpiritPoints, 100);
            fight.Cast<RagingTempest>();
            fight.Wait(0.5);
            return fight.Damage<RagingTempest>().Select(h => h.Target).Distinct().Count();
        }
    }

    [Fact]
    public void Raging_Tempest_Charges_Your_Attacks_Like_Thunder_Call()
    {
        var fight = StepFights.Tariq();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        var end = fight.CompletedAt("Raging Tempest") + 20;

        using var check = new Checks(fight);
        check.True(fight.TryCast<ChainLightning>().Succeeded);
        fight.Cast<SkullCrusher>();
        check.Equal(1, fight.Damage("Thunder Call: Skull Crusher").Count);

        fight.ResetCooldown<ChainLightning>();
        fight.WaitUntil(end - 0.1);
        check.True(fight.Stacks(RagingTempest.Buff) > 0, "Raging Tempest is up before its 20 seconds end");
        fight.WaitUntil(end + 0.1);
        check.False(fight.TryCast<ChainLightning>().Succeeded);
    }

    [Fact]
    public void Raging_Tempest_Removes_Thunder_Call_And_Blocks_It()
    {
        var fight = StepFights.Tariq();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<ThunderCall>();
        fight.Cast<RagingTempest>();
        var end = fight.CompletedAt("Raging Tempest") + 20;

        using var check = new Checks(fight);
        check.False(fight.Has(ThunderCall.Buff));
        fight.ResetCooldown<ThunderCall>();
        fight.WaitUntil(end - 0.1);
        check.False(fight.TryCast<ThunderCall>().Succeeded);
        fight.WaitUntil(end + 0.1);
        check.True(fight.TryCast<ThunderCall>().Succeeded);
    }

    [Fact]
    public void Raging_Tempest_Stacks_With_Each_Raging_Currents_Hit_Without_Extending()
    {
        var fight = StepFights.Tariq();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        var start = fight.CompletedAt("Raging Tempest");

        using var check = new Checks(fight);
        check.Equal(1, fight.Stacks(RagingTempest.Buff));
        check.Equal(0.01, fight.Expertise());

        fight.WaitUntil(start + 5.0);
        check.Equal(6, fight.Damage("Raging Currents").Count);
        check.Equal(7, fight.Stacks(RagingTempest.Buff));
        check.Equal(0.07, fight.Expertise());

        fight.WaitUntil(start + 20 - 0.1);
        check.True(fight.Stacks(RagingTempest.Buff) > 0);
        fight.WaitUntil(start + 20 + 0.1);
        check.Equal(0, fight.Stacks(RagingTempest.Buff));
    }

    [Fact]
    public void Raging_Currents_Strikes_With_Lightning()
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        fight.Wait(1.0);

        Assert.True(fight.Damage("Raging Currents").First().Value > 0);
    }

    [Fact]
    public void Heavy_Strike_Has_Lightning_During_Raging_Tempest()
    {
        var fight = StepFights.Tariq(enemies: 2);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();

        fight.Cast<HeavyStrike>();

        Assert.Equal(2, fight.Damage("Thunder Call: Heavy Strike").Count);
    }

    [Fact]
    public void Raging_Currents_Strikes_Random_Enemies()
    {
        var fight = StepFights.Tariq(haste: 0.02, enemies: 4);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        fight.Wait(21);
        var targets = fight.Damage("Raging Currents").Select(strike => strike.Target).ToList();

        using var check = new Checks(fight);
        check.Equal(26, targets.Count);
        check.True(targets.Distinct().Count() >= 2, "at least 2 different enemies struck");
    }
}
