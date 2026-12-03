using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqAbilities
{
    [Theory]
    [InlineData("Wild Swing")]
    [InlineData("Face Breaker")]
    [InlineData("Heavy Strike")]
    [InlineData("Skull Crusher")]
    [InlineData("Hammer Storm")]
    [InlineData("Culling Strike")]
    public void Each_Ability_Deals_Damage(string ability)
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast(ability);

        Assert.True(f.Damage(ability).First().Value > 0);
    }

    [Fact]
    public void Chain_Lightning_Deals_Damage()
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();

        Assert.True(f.Damage<ChainLightning>().First().Value > 0);
    }

    [Fact]
    public void Leap_Smash_Has_40_Percent_Crit_Chance_Of_Its_Own()
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast<LeapSmash>(crit: false);
        f.Wait(0.5);

        Assert.Equal(0.4, f.Damage<LeapSmash>().Single().CritChance, 1e-9);
    }

    [Fact]
    public void Wild_Swing_Cannot_Crit_And_Is_Increased_By_Crit_Chance()
    {
        var noCritScenario = StepFights.Tariq().WithoutDamageSpread();
        noCritScenario.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);

        noCritScenario.Cast<WildSwing>();
        double noCritSwingDamage = noCritScenario.Damage<WildSwing>().First().Value;

        var critScenario = StepFights.Tariq(crit: 0.3).WithoutDamageSpread();
        critScenario.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);

        critScenario.Cast<WildSwing>();
        double critSwingDamage = critScenario.Damage<WildSwing>().First().Value;

        AssertRatio(1.3, critSwingDamage / noCritSwingDamage);
    }

    [Fact]
    public void Wild_Swing_Gets_Nothing_From_Crit_Damage()
    {
        double WildSwingDamage(double gemPower)
        {
            var f = StepFights.Tariq(crit: 0.3, gemPower: new() { [GemColor.Amethyst] = gemPower }).WithoutDamageSpread();
            f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);
            f.Cast<WildSwing>();
            return f.Damage<WildSwing>().First().Value;
        }

        double expectedDamage = WildSwingDamage(1499);
        double actualDamage = WildSwingDamage(1500);

        AssertRatio(expectedDamage, actualDamage);
    }

    [Fact]
    public void Wild_Swing_Hits_Every_Enemy_Near()
    {
        var f = StepFights.Tariq(enemies: 3).WithoutDamageSpread();
        f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);

        f.Cast<WildSwing>();
        var hits = f.Damage<WildSwing>();

        using var check = new Checks(f);
        check.Equal(3, hits.Count);
        check.Equal(3, hits.Select(h => h.Target).Distinct().Count());
        foreach (var hit in hits) check.Equal(hits[0].Value, hit.Value, 1e-6, what: "a hit's damage against the first's");
    }

    [Fact]
    public void Wild_Swing_Falls_Off_Beyond_5_Enemies()
    {
        double FirstHit(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);
            f.Cast<WildSwing>();
            return f.Damage<WildSwing>()[0].Value;
        }

        AssertRatio(Math.Sqrt(5.0 / 10), FirstHit(10) / FirstHit(5));
    }

    [Fact]
    public void An_Avoided_Wild_Swing_Deals_No_Damage_But_Still_Gives_Fury()
    {
        var f = StepFights.Tariq(enemies: 2);
        f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? true : null);

        f.Cast<WildSwing>();

        using var check = new Checks(f);
        foreach (var hit in f.Damage<WildSwing>()) check.Equal(0.0, hit.Value, what: "an avoided hit's damage");
        check.Equal(3, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Wild_Swing_Is_Avoided_7_Percent_Of_The_Time_Per_Enemy()
    {
        var f = StepFights.Tariq(enemies: 2);
        var procs = f.ForceProcs(key => key == WildSwing.AvoidedProcKey ? false : null);

        f.Cast<WildSwing>();
        var rolls = procs.ChancesOf(WildSwing.AvoidedProcKey);

        using var check = new Checks(f);
        check.Equal(2, rolls.Count);
        foreach (double chance in rolls) check.Equal(0.07, chance, what: "an avoid roll's chance");
    }

    [Fact]
    public void Face_Breaker_Deals_Half_Its_Damage_To_Enemies_Near_The_Target_Without_Crit_Of_Its_Own()
    {
        var f = StepFights.Tariq(enemies: 3, crit: 0.5).WithoutDamageSpread();

        f.Cast<FaceBreaker>();
        var hits = f.Damage<FaceBreaker>();
        var target = hits.Single(h => h.Target == f.Enemy.Name);
        var splashes = hits.Where(h => h.Target != f.Enemy.Name).ToList();

        using var check = new Checks(f);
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
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Cast<FaceBreaker>();
            return f.Damage<FaceBreaker>().First(h => h.Target != f.Enemy.Name).Value;
        }

        AssertRatio(Math.Sqrt(12.0 / 16), Splash(17) / Splash(13));
    }

    [Fact]
    public void Heavy_Strike_Cleaves_The_Enemies_Near_The_Target()
    {
        var f = StepFights.Tariq(enemies: 3).WithoutDamageSpread();

        f.Cast<HeavyStrike>();
        var target = f.Ticks(HeavyStrike.TargetEffectId);
        var cleave = f.Ticks(HeavyStrike.CleaveEffectId);

        using var check = new Checks(f);
        check.Equal(1, target.Count);
        check.True(target[0].Target == f.Enemy.Name, "the hit is on the target");
        check.Equal(2, cleave.Count);
        check.False(cleave.Any(h => h.Target == f.Enemy.Name), "no cleave hit on the target");
        foreach (var hit in cleave) check.True(hit.Value > 0, "a cleave hit deals damage");
    }

    [Fact]
    public void Heavy_Strike_Cleave_Falls_Off_Beyond_8_Enemies()
    {
        double Cleave(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Cast<HeavyStrike>();
            return f.Ticks(HeavyStrike.CleaveEffectId)[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Cleave(13) / Cleave(9));
    }

    [Fact]
    public void Skull_Crusher_Hits_Only_Its_Target()
    {
        var f = StepFights.Tariq(enemies: 3);
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast<SkullCrusher>();
        var hits = f.Damage<SkullCrusher>();

        using var check = new Checks(f);
        check.Equal(1, hits.Count);
        check.True(hits[0].Target == f.Enemy.Name, "the hit is on the target");
    }

    [Fact]
    public void Hammer_Storm_Spins_3_Times_Each_35_Percent_Stronger_Than_The_One_Before()
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast<HammerStorm>();
        f.Wait(1.5);
        var spins = f.Damage<HammerStorm>();

        using var check = new Checks(f);
        check.Equal(3, spins.Count);
        check.Ratio(1.35, spins[1].Value / spins[0].Value);
        check.Ratio(1.35 * 1.35, spins[2].Value / spins[0].Value);
    }

    [Fact]
    public void Hammer_Storm_Hits_Every_Enemy_On_Each_Spin()
    {
        var f = StepFights.Tariq(enemies: 4);
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);

        f.Cast<HammerStorm>();
        f.Wait(1.5);
        var hits = f.Damage<HammerStorm>();

        using var check = new Checks(f);
        check.Equal(12, hits.Count);
        foreach (var spin in hits.Chunk(4)) check.Equal(4, spin.Select(h => h.Target).Distinct().Count(), what: "enemies hit by a spin");
    }

    [Fact]
    public void Hammer_Storm_Falls_Off_Beyond_12_Enemies()
    {
        double FirstSpinHit(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Set(Tariq.Fury, 100);
            f.SetHealth(0.2);
            f.Cast<HammerStorm>();
            return f.Damage<HammerStorm>()[0].Value;
        }

        AssertRatio(Math.Sqrt(12.0 / 16), FirstSpinHit(16) / FirstSpinHit(12));
    }

    [Fact]
    public void Culling_Strike_Needs_An_Enemy_At_30_Percent_Health_Or_Less()
    {
        var f = StepFights.Tariq();

        using var check = new Checks(f);
        f.SetHealth(0.31);
        check.False(f.TryCast<CullingStrike>().Succeeded);

        f.SetHealth(0.29);
        check.True(f.TryCast<CullingStrike>().Succeeded);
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
            var f = StepFights.Tariq().WithoutDamageSpread();
            f.SetHealth(0.2);
            f.Set(Tariq.Fury, furyGiven);
            f.Cast<CullingStrike>();
            return f.Damage<CullingStrike>().First().Value;
        }

        AssertRatio(times, Hit(fury) / Hit(0));
    }

    [Fact]
    public void Chain_Lightning_Needs_Thunder_Call()
    {
        var f = StepFights.Tariq();

        using var check = new Checks(f);
        check.False(f.TryCast<ChainLightning>().Succeeded);

        f.Cast<ThunderCall>();
        check.True(f.TryCast<ChainLightning>().Succeeded);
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
        var f = StepFights.Tariq();

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();

        var hits = f.Damage<ChainLightning>();
        using var check = new Checks(f);
        check.Equal(6, hits.Count);
        foreach (var hit in hits) check.True(hit.Target == f.Enemy.Name, "a hit on the single enemy");
    }

    [Fact]
    public void Leap_Smash_Hits_Every_Enemy_Near_The_Target()
    {
        var f = StepFights.Tariq(enemies: 3);

        f.Cast<LeapSmash>();
        f.Wait(0.5);

        Assert.Equal(3, f.Damage<LeapSmash>().Select(h => h.Target).Distinct().Count());
    }

    [Fact]
    public void Leap_Smash_Falls_Off_Beyond_8_Enemies()
    {
        double Hit(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Cast<LeapSmash>(crit: false);
            f.Wait(0.5);
            return f.Damage<LeapSmash>()[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Hit(12) / Hit(8));
    }

    [Fact]
    public void Thunder_Call_Lasts_21_Seconds()
    {
        var f = StepFights.Tariq();

        f.Cast<ThunderCall>();
        double end = f.CompletedAt("Thunder Call") + 21;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(ThunderCall.Buff));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(ThunderCall.Buff));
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
        var f = StepFights.Tariq(enemies: 3);

        f.Cast<ThunderCall>();

        f.Cast<HeavyStrike>();

        Assert.Equal(
            [
                LogIds.Effect(HeavyStrike.TargetEffectId),
                LogIds.Effect(HeavyStrike.CleaveEffectId), LogIds.Effect(HeavyStrike.CleaveEffectId),
                LogIds.Effect(HeavyStrike.LightningEffectId), LogIds.Effect(HeavyStrike.LightningEffectId), LogIds.Effect(HeavyStrike.LightningEffectId),
            ],
            f.AllDamage().Select(hit => hit.AbilityId));
    }

    [Fact]
    public void Hammer_Storm_Spin_Hits_Every_Enemy_With_Physical_Then_Every_Enemy_With_Lightning()
    {
        var f = StepFights.Tariq(enemies: 2);
        f.Set(Tariq.Fury, 100);

        f.Cast<ThunderCall>();

        f.Cast<HammerStorm>();

        Assert.Equal(["Hammer Storm", "Hammer Storm", "Thunder Call: Hammer Storm", "Thunder Call: Hammer Storm"],
            f.AllDamage().Take(4).Select(hit => hit.Name));
    }

    [Fact]
    public void Hammer_Storm_Lightning_Falls_Off_Beyond_15_Enemies()
    {
        (double Physical, double Lightning) FirstSpin(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Set(Tariq.Fury, 100);
            f.Cast<ThunderCall>();
            f.Cast<HammerStorm>();
            return (f.Damage<HammerStorm>()[0].Value, f.Damage("Thunder Call: Hammer Storm")[0].Value);
        }

        var sixteenEnemySpin = FirstSpin(16);

        using var check = new Checks();
        check.Ratio(Math.Sqrt(12.0 / 16), sixteenEnemySpin.Physical / FirstSpin(12).Physical);
        check.Ratio(Math.Sqrt(15.0 / 16), sixteenEnemySpin.Lightning / FirstSpin(15).Lightning);
    }

    [Fact]
    public void Skull_Crusher_Thunder_Bolt_Strikes_The_Cast_Target()
    {
        var f = StepFights.Tariq(enemies: 2);
        f.Set(Tariq.Fury, 100);
        var second = f.Enemies()[1];

        f.Cast<ThunderCall>();

        f.Cast<SkullCrusher>(target: second);

        using var check = new Checks(f);
        check.True(f.Damage("Thunder Call: Skull Crusher").Single().Target == second.Name, "the bolt is on the second enemy");
        check.True(f.Damage<SkullCrusher>().Single().Target == second.Name, "the physical hit is on the second enemy");
    }

    [Fact]
    public void Focused_Wrath_Adds_10_Percent_Damage_To_The_Next_Two_Casts()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);

        plainScenario.Cast<SkullCrusher>();
        double plainCrusherDamage = plainScenario.Damage<SkullCrusher>().First().Value;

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
        for (int i = 0; i < 3; i++)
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
            var f = StepFights.Tariq().WithoutDamageSpread();
            f.Set(Tariq.Fury, 100);
            f.Cast<ThunderCall>();
            if (wrath) f.Cast<FocusedWrath>();
            f.Cast<SkullCrusher>();
            return f.Damage("Thunder Call: Skull Crusher").Single().Value;
        }

        AssertRatio(1.1, Bolt(wrath: true) / Bolt(wrath: false));
    }

    [Fact]
    public void Focused_Wrath_Holds_3_Stacks_At_Most()
    {
        var f = StepFights.Tariq(talents: [MouthForWar.TalentId]);

        f.Cast<FocusedWrath>();

        f.Cast<LeapSmash>();
        f.Wait(0.5);
        Assert.Equal(3, f.Stacks(FocusedWrath.Buff));

        f.ResetCooldown<LeapSmash>();
        f.Cast<LeapSmash>();
        f.Wait(0.5);
        Assert.Equal(3, f.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void Raging_Tempest_Leaps_And_Falls_Off_Beyond_5_Enemies()
    {
        StepEvent Leap(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Set(Hero.SpiritPoints, 100);
            f.Cast<RagingTempest>();
            f.Wait(0.5);
            return f.Damage<RagingTempest>().First();
        }

        Assert.Equal(5, StepFightsEnemiesHit(5));
        AssertRatio(Math.Sqrt(5.0 / 10), Leap(10).Value / Leap(5).Value);

        int StepFightsEnemiesHit(int enemies)
        {
            var f = StepFights.Tariq(enemies: enemies).WithoutDamageSpread();
            f.Set(Hero.SpiritPoints, 100);
            f.Cast<RagingTempest>();
            f.Wait(0.5);
            return f.Damage<RagingTempest>().Select(h => h.Target).Distinct().Count();
        }
    }

    [Fact]
    public void Raging_Tempest_Charges_Your_Attacks_Like_Thunder_Call()
    {
        var f = StepFights.Tariq();
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();
        double end = f.CompletedAt("Raging Tempest") + 20;

        using var check = new Checks(f);
        check.True(f.TryCast<ChainLightning>().Succeeded);
        f.Cast<SkullCrusher>();
        check.Equal(1, f.Damage("Thunder Call: Skull Crusher").Count);

        f.ResetCooldown<ChainLightning>();
        f.WaitUntil(end - 0.1);
        check.True(f.Stacks(RagingTempest.Buff) > 0, "Raging Tempest is up before its 20 seconds end");
        f.WaitUntil(end + 0.1);
        check.False(f.TryCast<ChainLightning>().Succeeded);
    }

    [Fact]
    public void Raging_Tempest_Removes_Thunder_Call_And_Blocks_It()
    {
        var f = StepFights.Tariq();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<ThunderCall>();
        f.Cast<RagingTempest>();
        double end = f.CompletedAt("Raging Tempest") + 20;

        using var check = new Checks(f);
        check.False(f.Has(ThunderCall.Buff));
        f.ResetCooldown<ThunderCall>();
        f.WaitUntil(end - 0.1);
        check.False(f.TryCast<ThunderCall>().Succeeded);
        f.WaitUntil(end + 0.1);
        check.True(f.TryCast<ThunderCall>().Succeeded);
    }

    [Fact]
    public void Raging_Tempest_Stacks_With_Each_Raging_Currents_Hit_Without_Extending()
    {
        var f = StepFights.Tariq();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();
        double start = f.CompletedAt("Raging Tempest");

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(RagingTempest.Buff));
        check.Equal(0.01, f.Expertise());

        f.WaitUntil(start + 5.0);
        check.Equal(6, f.Damage("Raging Currents").Count);
        check.Equal(7, f.Stacks(RagingTempest.Buff));
        check.Equal(0.07, f.Expertise());

        f.WaitUntil(start + 20 - 0.1);
        check.True(f.Stacks(RagingTempest.Buff) > 0);
        f.WaitUntil(start + 20 + 0.1);
        check.Equal(0, f.Stacks(RagingTempest.Buff));
    }

    [Fact]
    public void Raging_Currents_Strikes_With_Lightning()
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();
        f.Wait(1.0);

        Assert.True(f.Damage("Raging Currents").First().Value > 0);
    }

    [Fact]
    public void Heavy_Strike_Has_Lightning_During_Raging_Tempest()
    {
        var f = StepFights.Tariq(enemies: 2);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();

        f.Cast<HeavyStrike>();

        Assert.Equal(2, f.Damage("Thunder Call: Heavy Strike").Count);
    }

    [Fact]
    public void Raging_Currents_Strikes_Random_Enemies()
    {
        var f = StepFights.Tariq(haste: 0.02, enemies: 4);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();
        f.Wait(21);
        var targets = f.Damage("Raging Currents").Select(strike => strike.Target).ToList();

        using var check = new Checks(f);
        check.Equal(26, targets.Count);
        check.True(targets.Distinct().Count() >= 2, "at least 2 different enemies struck");
    }
}
