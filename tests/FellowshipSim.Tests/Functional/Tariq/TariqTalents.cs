using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqTalents
{
    private static StepDriver WithTalent(int talent, int enemies = 1, double crit = 0)
    {
        var f = StepFights.Tariq(enemies: enemies, talents: [talent], crit: crit);
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);
        return f;
    }

    private static double PlainHit<T>() where T : Ability
    {
        var f = StepFights.Tariq().WithoutDamageSpread();
        f.Set(Tariq.Fury, 100);
        f.SetHealth(0.2);
        f.Cast<T>();
        return f.Damage<T>().First().Value;
    }

    private static double ReadyAt<T>(StepDriver f) where T : Ability =>
        f.Seconds() + f.Hero.GetCooldownRemains(f.Ability<T>(), f.Now);

    [Fact]
    public void Left_Hand_Path_Gives_Face_Breaker_40_Percent_Crit_Chance()
    {
        var f = WithTalent(LeftHandPath.TalentId, crit: 0.1);

        f.Cast<FaceBreaker>();
        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Equal(0.5, f.Damage<FaceBreaker>()[0].CritChance);
        check.Equal(0.1, f.Damage<SkullCrusher>()[0].CritChance);
    }

    [Fact]
    public void Ride_The_Lightning_Gives_5_Percent_Haste_During_Thunder_Call()
    {
        var f = WithTalent(RideTheLightning.TalentId);

        f.Cast<ThunderCall>();
        double end = f.CompletedAt("Thunder Call") + 21;

        f.WaitUntil(end - 0.1);
        Assert.Equal(0.05, f.Haste(), 1e-9);
        f.WaitUntil(end + 0.1);
        Assert.Equal(0.0, f.Haste(), 1e-9);
    }

    [Fact]
    public void Ride_The_Lightning_Generates_About_30_Fury_Over_Thunder_Call()
    {
        var f = StepFights.Tariq(talents: [RideTheLightning.TalentId]);

        f.Cast<ThunderCall>();
        double end = f.CompletedAt("Thunder Call") + 21;
        f.WaitUntil(end + 0.1);
        double furyAtTheEnd = f.Amount(Tariq.Fury);
        f.WaitUntil(end + 4.1);

        using var check = new Checks(f);
        check.True(furyAtTheEnd >= 30.0 && furyAtTheEnd <= 31.7);
        check.Equal(furyAtTheEnd, f.Amount(Tariq.Fury));
    }

    [Fact]
    public void Ride_The_Lightning_Generates_Fury_During_Raging_Tempest()
    {
        var f = StepFights.Tariq(talents: [RideTheLightning.TalentId]);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<RagingTempest>();
        double end = f.CompletedAt("Raging Tempest") + 20;

        f.WaitUntil(end - 15);
        Assert.True(f.Amount(Tariq.Fury) > 5);

        f.WaitUntil(end + 0.1);
        double furyAtTheEnd = f.Amount(Tariq.Fury);
        f.WaitUntil(end + 5.1);
        Assert.Equal(furyAtTheEnd, f.Amount(Tariq.Fury), 1e-9);
    }

    [Fact]
    public void Bloodline_And_Ride_The_Lightning_Both_Give_Fury_During_Thunder_Call()
    {
        var bloodlineScenario = StepFights.Tariq(talents: [Bloodline.TalentId]);

        bloodlineScenario.Cast<ThunderCall>();
        bloodlineScenario.Wait(10.05);
        double bloodlineFury = bloodlineScenario.Amount(Tariq.Fury);

        var bothScenario = StepFights.Tariq(talents: [Bloodline.TalentId, RideTheLightning.TalentId]);

        bothScenario.Cast<ThunderCall>();
        bothScenario.Wait(10.05);
        double bothFury = bothScenario.Amount(Tariq.Fury);

        Assert.True(bothFury - bloodlineFury > 10, $"{bothFury} against {bloodlineFury}");
    }

    [Fact]
    public void Square_Hammer_Stacks_With_Heavy_Strike_Up_To_5_For_20_Seconds()
    {
        var f = WithTalent(SquareHammer.TalentId);

        f.Cast<HeavyStrike>();
        Assert.Equal(1, f.Stacks(SquareHammer.Stacks));

        f.Apply(SquareHammer.Stacks, stacks: 5);
        f.CastWhenReady("Heavy Strike");
        double cast = f.CompletedAt("Heavy Strike");
        Assert.Equal(5, f.Stacks(SquareHammer.Stacks));

        double end = cast + 20;
        f.WaitUntil(end - 0.1);
        Assert.Equal(5, f.Stacks(SquareHammer.Stacks));
        f.WaitUntil(end + 0.1);
        Assert.Equal(0, f.Stacks(SquareHammer.Stacks));
    }

    [Theory]
    [InlineData("Skull Crusher")]
    [InlineData("Hammer Storm")]
    public void Square_Hammer_Is_Consumed_By_The_Next_Spender_And_Shortens_Thunder_Call(string spender)
    {
        var f = WithTalent(SquareHammer.TalentId);

        f.Cast<ThunderCall>();
        f.Apply(SquareHammer.Stacks, stacks: 3);

        f.Cast(spender);

        using var check = new Checks(f);
        check.Equal(0, f.Stacks(SquareHammer.Stacks));
        check.Equal(42.0, ReadyAt<ThunderCall>(f), 0.002);
    }

    [Fact]
    public void Square_Hammer_Gives_8_Percent_Expertise_For_4_Seconds_When_Consumed()
    {
        double plainDamage = PlainHit<SkullCrusher>();
        var f = WithTalent(SquareHammer.TalentId).WithoutDamageSpread();
        f.Apply(SquareHammer.Stacks, stacks: 2);
        Assert.Equal(0.0, f.Expertise(), 1e-9);

        f.Cast<SkullCrusher>();
        double end = f.CompletedAt("Skull Crusher") + 4;

        AssertRatio(1.08, f.Damage<SkullCrusher>().First().Value / plainDamage);
        Assert.Equal(0.08, f.Expertise(), 1e-9);
        f.WaitUntil(end - 0.1);
        Assert.Equal(0.08, f.Expertise(), 1e-9);
        f.WaitUntil(end + 0.1);
        Assert.Equal(0.0, f.Expertise(), 1e-9);
    }

    [Fact]
    public void Square_Hammer_Does_Nothing_Without_Stacks()
    {
        var f = WithTalent(SquareHammer.TalentId);

        f.Cast<ThunderCall>();

        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Equal(0.0, f.Expertise());
        check.Equal(45.0, ReadyAt<ThunderCall>(f), 0.002);
    }

    [Fact]
    public void High_Road_Gives_20_Fury_When_Leap_Smash_Hits()
    {
        var f = WithTalent(HighRoad.TalentId, enemies: 3);
        f.Set(Tariq.Fury, 0);

        f.Cast<LeapSmash>();
        Assert.Equal(0, f.Amount(Tariq.Fury));
        f.Wait(0.5);

        Assert.Equal(new[] { 20.0 }, f.Gains("Fury").Select(gain => gain.Value));
    }

    [Fact]
    public void High_Road_Shortens_Leap_Smash_By_10_Seconds_When_It_Hits_Nothing()
    {
        var f = WithTalent(HighRoad.TalentId);
        f.Set(Tariq.Fury, 0);
        f.Defeat(f.Enemy);

        f.Cast<LeapSmash>();
        f.Wait(0.5);

        using var check = new Checks(f);
        check.Equal(10.0, ReadyAt<LeapSmash>(f), 0.002);
        check.Equal(0, f.Gains("Fury").Count);
    }

    [Fact]
    public void Blood_And_Thunder_Casts_A_Free_Chain_Lightning_With_Heavy_Strike()
    {
        var f = WithTalent(BloodAndThunder.TalentId);

        f.Cast<ThunderCall>();
        var procs = f.ForceProcs(key => key == BloodAndThunder.ProcKey ? true : null);

        f.Cast<HeavyStrike>();
        f.Wait(1);

        var chances = procs.ChancesOf(BloodAndThunder.ProcKey);
        using var check = new Checks(f);
        check.Equal(6, f.Damage<ChainLightning>().Count);
        check.True(f.TryCast<ChainLightning>().Succeeded);
        check.Equal(1, chances.Count);
        check.Equal(0.2, chances[0]);
    }

    [Fact]
    public void Blood_And_Thunder_Does_Nothing_When_It_Does_Not_Proc()
    {
        var f = WithTalent(BloodAndThunder.TalentId);

        f.Cast<ThunderCall>();
        f.ForceProcs(key => key == BloodAndThunder.ProcKey ? false : null);

        f.Cast<HeavyStrike>();
        f.Wait(1);

        Assert.Empty(f.Damage<ChainLightning>());
    }

    [Fact(Skip = "Whether a free Chain Lightning needs Thunder Call is not known: to check in game")]
    public void Blood_And_Thunder_Chain_Lightning_Works_Without_Thunder_Call()
    {
        var f = WithTalent(BloodAndThunder.TalentId);
        f.ForceProcs(key => key == BloodAndThunder.ProcKey ? true : null);

        f.Cast<HeavyStrike>();
        f.Wait(1);

        Assert.Equal(6, f.Damage<ChainLightning>().Count);
    }

    [Fact]
    public void Bloodline_Generates_1_Fury_Every_Second_In_Combat()
    {
        var f = WithTalent(Bloodline.TalentId);
        f.Set(Tariq.Fury, 0);

        f.Wait(10.05);

        using var check = new Checks(f);
        check.Equal(10, f.Amount(Tariq.Fury));
        foreach (var gain in f.Gains("Fury")) check.Equal(1.0, gain.Value, what: $"the gain at {gain.Time.TotalSeconds:F3}s");
    }

    [Fact]
    public void Bloodline_Generates_No_Fury_Out_Of_Combat()
    {
        var f = StepFights.Tariq(enemies: 0, talents: [Bloodline.TalentId]);

        f.Wait(10);

        Assert.Equal(0, f.Amount(Tariq.Fury));
    }

    [Fact(Skip = "Follows the combat logs (+50% per enemy), not the tooltip's +65%: to check against the game")]
    public void The_Motherload_Adds_50_Percent_Per_Other_Enemy_The_Arc_Hits()
    {
        var crowdScenario = WithTalent(TheMotherload.TalentId, enemies: 3);

        crowdScenario.Cast<ThunderCall>();
        crowdScenario.Cast<ChainLightning>();
        var crowdHits = crowdScenario.Damage<ChainLightning>();

        var singleScenario = WithTalent(TheMotherload.TalentId);

        singleScenario.Cast<ThunderCall>();
        singleScenario.Cast<ChainLightning>();
        var singleHits = singleScenario.Damage<ChainLightning>();

        Assert.Equal(6, crowdHits.Count);
        Assert.Equal(new[] { 1.0, 1.5, 2.0, 2.0, 2.0, 2.0 }, crowdHits.Select(h => h.Value / crowdHits[0].Value).ToArray(),
            (a, b) => Math.Abs(a - b) < RatioTolerance);
        Assert.All(singleHits, h => Assert.Equal(singleHits[0].Value, h.Value, 1e-6));
    }

    [Fact(Skip = "Follows the combat logs (+50% per enemy), not the tooltip's +65%: to check against the game")]
    public void Thunderstruck_And_The_Motherload_Add_Up_On_One_Arc()
    {
        var f = StepFights.Tariq(enemies: 3, talents: [Thunderstruck.TalentId, TheMotherload.TalentId]);
        f.Set(Tariq.Fury, 100);

        f.Cast<ThunderCall>();

        f.Cast<ChainLightning>();
        var hits = f.Damage<ChainLightning>();

        Assert.Equal(9, hits.Count);
        Assert.Equal(new[] { 1.0, 1.5, 2.0, 2.0, 2.0, 2.0, 2.0, 2.0, 2.0 }, hits.Select(h => h.Value / hits[0].Value).ToArray(),
            (a, b) => Math.Abs(a - b) < RatioTolerance);
    }

    [Fact]
    public void Mouth_For_War_Gives_A_Stack_Of_Focused_Wrath_Per_Leap_Smash()
    {
        var f = WithTalent(MouthForWar.TalentId, enemies: 3);

        f.Cast<LeapSmash>();
        Assert.Equal(0, f.Stacks(FocusedWrath.Buff));
        f.Wait(0.5);
        Assert.Equal(1, f.Stacks(FocusedWrath.Buff));

        f.ResetCooldown<LeapSmash>();
        f.Cast<LeapSmash>();
        f.Wait(0.5);
        Assert.Equal(2, f.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void A_Stack_From_Mouth_For_War_Makes_The_Next_Skull_Crusher_Cheaper()
    {
        var f = WithTalent(MouthForWar.TalentId);

        f.Cast<LeapSmash>();
        f.Wait(0.5);

        f.Cast<SkullCrusher>();

        Assert.Equal([12.0], f.Spends("Fury").Select(spend => spend.Value));
    }

    [Fact]
    public void Thunderstruck_Adds_3_Bounces_To_Chain_Lightning()
    {
        var f = WithTalent(Thunderstruck.TalentId);
        f.Set(Tariq.Fury, 0);

        f.Cast<ThunderCall>();

        f.Cast<ChainLightning>();
        var hits = f.Damage<ChainLightning>();

        using var check = new Checks(f);
        check.Equal(9, hits.Count);
        check.Equal(10.8, f.Amount(Tariq.Fury), 1e-6);
    }

    [Fact]
    public void Pneuma_Gives_A_Spirit_Point_With_Each_Culling_Strike()
    {
        var f = WithTalent(Pneuma.TalentId);
        f.Set(Tariq.Fury, 20);

        double before = f.Amount(Hero.SpiritPoints);
        f.Cast<CullingStrike>();
        Assert.Equal(1, f.Amount(Hero.SpiritPoints) - before, 1e-9);

        f.Wait(6);
        f.Set(Tariq.Fury, 0);
        before = f.Amount(Hero.SpiritPoints);
        f.Cast<CullingStrike>();
        Assert.Equal(1, f.Amount(Hero.SpiritPoints) - before, 1e-9);
    }

    [Fact]
    public void Sledgehammer_Deals_10_Percent_Of_Skull_Crusher_To_Enemies_Near()
    {
        var f = WithTalent(Sledgehammer.TalentId, enemies: 3, crit: 0.5).WithoutDamageSpread();

        f.Cast<SkullCrusher>();
        var hit = f.Damage<SkullCrusher>().Single();
        var splashes = f.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.DoesNotContain(splashes, s => s.Target == f.Enemy.Name);
        Assert.All(splashes, s =>
        {
            AssertRatio(0.1, s.Value / hit.Value);
            Assert.Equal(0.0, s.CritChance, 1e-9);
        });
    }

    [Fact]
    public void Sledgehammer_Does_Not_Splash_The_Thunder_Bolt()
    {
        var f = WithTalent(Sledgehammer.TalentId, enemies: 3).WithoutDamageSpread();

        f.Cast<ThunderCall>();

        f.Cast<SkullCrusher>();
        double physicalHit = f.Damage<SkullCrusher>().First().Value;
        var splashes = f.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.All(splashes, s => AssertRatio(0.1, s.Value / physicalHit));
    }

    [Fact]
    public void Sledgehammer_Falls_Off_Beyond_8_Enemies()
    {
        double Splash(int enemies)
        {
            var f = WithTalent(Sledgehammer.TalentId, enemies: enemies).WithoutDamageSpread();
            f.Cast<SkullCrusher>();
            return f.Damage("Sledgehammer")[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Splash(13) / Splash(9));
    }

    [Fact]
    public void Sledgehammer_Takes_A_Tenth_Of_The_Boosted_Hit()
    {
        var f = StepFights.Tariq(enemies: 3, talents: [Sledgehammer.TalentId, ThemBones.TalentId]).WithoutDamageSpread();
        f.Set(Tariq.Fury, 100);
        f.ForceProcs(key => key == ThemBones.ProcKey ? true : null);

        f.Cast<FocusedWrath>();

        f.Cast<SkullCrusher>();
        var hit = f.Damage<SkullCrusher>().Single();
        var splashes = f.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.All(splashes, s => AssertRatio(0.1, s.Value / hit.Value));
    }

    [Fact]
    public void Far_Beyond_Driven_Gives_1_5_Percent_Spirit_Per_Heavy_Strike_Up_To_5_For_20_Seconds()
    {
        var f = WithTalent(FarBeyondDriven.TalentId);

        f.Cast<HeavyStrike>();
        Assert.Equal(0.015, f.Spirit(), 1e-9);

        f.Apply(FarBeyondDriven.Buff, stacks: 5);
        f.CastWhenReady("Heavy Strike");
        double cast = f.CompletedAt("Heavy Strike");
        Assert.Equal(5, f.Stacks(FarBeyondDriven.Buff));
        Assert.Equal(0.075, f.Spirit(), 1e-9);

        double end = cast + 20;
        f.WaitUntil(end - 0.1);
        Assert.Equal(0.075, f.Spirit(), 1e-9);
        f.WaitUntil(end + 0.1);
        Assert.Equal(0.0, f.Spirit(), 1e-9);
    }

    [Fact]
    public void Kill_Em_All_Resets_Heavy_Strike_And_Gives_2_Stacks_For_8_Seconds()
    {
        var f = WithTalent(KillEmAll.TalentId);
        bool proc = false;
        var procs = f.ForceProcs(key => key == KillEmAll.ProcKey ? proc : null);

        f.Cast<HeavyStrike>();
        Assert.False(f.TryCast<HeavyStrike>().Succeeded);
        f.Cast<ThunderCall>();
        f.Cast<FocusedWrath>();
        Assert.DoesNotContain(procs.Rolls.Skip(1), r => r.Key == KillEmAll.ProcKey);

        proc = true;
        f.Cast<WildSwing>();

        Assert.Equal(2, f.Stacks(KillEmAll.Buff));
        Assert.Equal(0.1, procs.ChancesOf(KillEmAll.ProcKey).Last(), 1e-9);
        Assert.Equal(0.0, f.Hero.GetCooldownRemains(f.Hero.GetAbility("Heavy Strike")!, f.Now), 1e-9);
        double end = f.CompletedAt("Wild Swing") + 8;
        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Stacks(KillEmAll.Buff));
        f.WaitUntil(end + 0.1);
        Assert.Equal(0, f.Stacks(KillEmAll.Buff));
    }

    [Fact]
    public void Kill_Em_All_Makes_The_Next_Two_Heavy_Strikes_Deal_150_Percent_More()
    {
        double plainDamage = PlainHit<HeavyStrike>();
        var f = WithTalent(KillEmAll.TalentId).WithoutDamageSpread();
        f.ForceProcs(key => key == KillEmAll.ProcKey ? false : null);
        f.Apply(KillEmAll.Buff, stacks: 2);

        f.Cast<HeavyStrike>();
        Assert.Equal(1, f.Stacks(KillEmAll.Buff));
        f.CastWhenReady("Heavy Strike");
        Assert.Equal(0, f.Stacks(KillEmAll.Buff));
        f.CastWhenReady("Heavy Strike");

        var hits = f.Ticks(HeavyStrike.TargetEffectId);
        using var check = new Checks(f);
        check.Ratio(2.5, hits[0].Value / plainDamage);
        check.Ratio(2.5, hits[1].Value / plainDamage);
        check.Ratio(1.0, hits[2].Value / plainDamage);
    }

    [Fact]
    public void Kill_Em_All_Makes_The_Heavy_Strike_Cooldown_Recover_2_6_Times_As_Fast()
    {
        var f = WithTalent(KillEmAll.TalentId);
        f.ForceProcs(key => key == KillEmAll.ProcKey ? false : null);
        f.Apply(KillEmAll.Buff, stacks: 2);

        f.Cast<HeavyStrike>();
        Assert.Equal(1, f.Stacks(KillEmAll.Buff));
        double end = f.CompletedAt("Heavy Strike") + 8.0 / 2.6;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<HeavyStrike>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<HeavyStrike>());
    }

    [Fact]
    public void A_Heavy_Strike_Triggers_All_Its_Talents()
    {
        var f = StepFights.Tariq(talents: [SquareHammer.TalentId, FarBeyondDriven.TalentId, KillEmAll.TalentId, BloodAndThunder.TalentId]);
        f.Set(Tariq.Fury, 100);
        var procs = f.ForceProcs(key => key is KillEmAll.ProcKey or BloodAndThunder.ProcKey ? false : null);

        f.Cast<HeavyStrike>();

        using var check = new Checks(f);
        check.Equal(1, f.Stacks(SquareHammer.Stacks));
        check.Equal(1, f.Stacks(FarBeyondDriven.Buff));
        check.Equal(0, procs.ChancesOf(KillEmAll.ProcKey).Count);
        check.Equal(1, procs.ChancesOf(BloodAndThunder.ProcKey).Count);
    }

    [Fact]
    public void Ace_Of_Spades_Gives_Chain_Lightning_2_Charges()
    {
        var f = WithTalent(AceOfSpades.TalentId);

        f.Cast<ThunderCall>();
        f.ForceProcs(key => key == AceOfSpades.ProcKey ? false : null);

        f.Cast<ChainLightning>();
        double end = f.CompletedAt("Chain Lightning") + 8;
        f.Cast<ChainLightning>();
        Assert.False(f.TryCast<ChainLightning>().Succeeded);

        f.WaitUntil(end - 0.1);
        Assert.False(f.TryCast<ChainLightning>().Succeeded);
        f.WaitUntil(end + 0.1);
        Assert.True(f.TryCast<ChainLightning>().Succeeded);
    }

    [Fact]
    public void Ace_Of_Spades_Casts_A_Free_Chain_Lightning_At_3_Procs_Per_Minute()
    {
        var f = WithTalent(AceOfSpades.TalentId);
        var procs = f.ForceProcs(key => key == AceOfSpades.ProcKey ? true : null);
        f.Wait(10);

        f.Cast<SkullCrusher>();
        f.Wait(1);

        var chances = procs.ChancesOf(AceOfSpades.ProcKey);
        Assert.Single(chances);
        Assert.Equal(3.0 * 10 / 60, chances[0], 1e-9);
        Assert.Equal(6, f.Damage<ChainLightning>().Count);

        f.Cast<ThunderCall>();
        f.Cast<ChainLightning>();
        Assert.True(f.TryCast<ChainLightning>().Succeeded);
    }

    [Fact(Skip = "Whether Ace of Spades rolls for thunder bolts and each Hammer Storm spin separately is not known: to check in game")]
    public void Ace_Of_Spades_Rolls_For_Every_Damage_Dealt_By_Skull_Crusher_And_Hammer_Storm()
    {
        var f = WithTalent(AceOfSpades.TalentId);
        var procs = f.ForceProcs(key => key == AceOfSpades.ProcKey ? false : null);

        f.Cast<ThunderCall>();
        f.Cast<SkullCrusher>();
        Assert.Equal(2, procs.ChancesOf(AceOfSpades.ProcKey).Count);

        f.Cast<HammerStorm>();
        f.Wait(1.5);

        Assert.Equal(2 + 6, procs.ChancesOf(AceOfSpades.ProcKey).Count);
    }

    [Fact]
    public void Ace_Of_Spades_Free_Chain_Lightning_Has_Thunderstruck_Bounces()
    {
        var f = StepFights.Tariq(talents: [AceOfSpades.TalentId, Thunderstruck.TalentId]);
        f.Set(Tariq.Fury, 100);
        f.ForceProcs(key => key == AceOfSpades.ProcKey ? true : null);
        f.Wait(10);

        f.Cast<SkullCrusher>();
        f.Wait(1);

        Assert.Equal(9, f.Damage<ChainLightning>().Count);
    }

    [Fact]
    public void Schism_Makes_The_Next_Other_Spender_Deal_150_Percent_More()
    {
        double plainStormDamage = PlainHit<HammerStorm>();
        double plainCrusherDamage = PlainHit<SkullCrusher>();
        var f = WithTalent(Schism.TalentId).WithoutDamageSpread();
        f.Set(Tariq.Fury, 200);
        var procs = f.ForceProcs(key => key is Schism.SkullCrusherProcKey or Schism.HammerStormProcKey ? true : null);

        f.Cast<SkullCrusher>();
        Assert.Equal(1, f.Stacks(Schism.HammerStormBuff));
        f.Cast<HammerStorm>();
        Assert.Equal(1, f.Stacks(Schism.SkullCrusherBuff));
        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Ratio(2.5, f.Damage<HammerStorm>()[0].Value / plainStormDamage);
        check.Ratio(2.5, f.Damage<SkullCrusher>()[1].Value / plainCrusherDamage);
        check.Equal(3, procs.ChancesOf(Schism.SkullCrusherProcKey).Count + procs.ChancesOf(Schism.HammerStormProcKey).Count);
    }

    [Fact]
    public void Schism_Has_Bad_Luck_Protection()
    {
        double step = BadLuckProtection.StepFor(0.35);
        var f = WithTalent(Schism.TalentId);
        int roll = 0;
        var procs = f.ForceProcs(key => key == Schism.HammerStormProcKey ? ++roll == 3 : null);

        for (int i = 0; i < 4; i++)
        {
            f.Set(Tariq.Fury, 100);
            f.CastWhenReady("Skull Crusher");
        }

        var chances = procs.ChancesOf(Schism.HammerStormProcKey);
        using var check = new Checks(f);
        check.Equal(4, chances.Count);
        check.Equal(step, chances[0]);
        check.Equal(2 * step, chances[1]);
        check.Equal(3 * step, chances[2]);
        check.Equal(step, chances[3]);
    }

    [Fact]
    public void Schism_Stacks_Up_To_2()
    {
        var f = WithTalent(Schism.TalentId);
        f.ForceProcs(key => key == Schism.HammerStormProcKey ? true : null);

        f.Cast<SkullCrusher>();
        f.Cast<SkullCrusher>();
        f.Cast<SkullCrusher>();

        Assert.Equal(2, f.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Schism_Does_Not_Boost_The_Same_Spender()
    {
        var f = WithTalent(Schism.TalentId);
        f.ForceProcs(key => key is Schism.SkullCrusherProcKey or Schism.HammerStormProcKey ? true : null);

        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Equal(0, f.Stacks(Schism.SkullCrusherBuff));
        check.Equal(1, f.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Focused_Wrath_And_Schism_Multiply_On_One_Skull_Crusher()
    {
        double plainDamage = PlainHit<SkullCrusher>();
        var f = WithTalent(Schism.TalentId).WithoutDamageSpread();
        f.ForceProcs(key => key is Schism.SkullCrusherProcKey or Schism.HammerStormProcKey ? false : null);
        f.Apply(Schism.SkullCrusherBuff);

        f.Cast<FocusedWrath>();

        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Ratio(1.1 * 2.5, f.Damage<SkullCrusher>().First().Value / plainDamage);
        check.Equal(0, f.Stacks(Schism.SkullCrusherBuff));
        check.Equal(1, f.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void Schism_Boosts_All_Three_Spins_Of_Hammer_Storm()
    {
        var plainScenario = StepFights.Tariq().WithoutDamageSpread();
        plainScenario.Set(Tariq.Fury, 100);

        plainScenario.Cast<HammerStorm>();
        plainScenario.Wait(1.5);
        var plainSpins = plainScenario.Damage<HammerStorm>();

        var schismScenario = StepFights.Tariq(talents: [Schism.TalentId]).WithoutDamageSpread();
        schismScenario.Set(Tariq.Fury, 100);
        schismScenario.ForceProcs(key => key is Schism.SkullCrusherProcKey or Schism.HammerStormProcKey ? false : null);
        schismScenario.Apply(Schism.HammerStormBuff);

        schismScenario.Cast<HammerStorm>();
        schismScenario.Wait(1.5);
        var schismSpins = schismScenario.Damage<HammerStorm>();

        using var check = new Checks(schismScenario);
        for (int i = 0; i < 3; i++) check.Ratio(2.5, schismSpins[i].Value / plainSpins[i].Value, what: $"spin {i + 1} over the plain one");
        check.Equal(0, schismScenario.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Them_Bones_Adds_100_Percent_Crit_Chance_To_Skull_Crusher_And_Its_Thunder_Bolt()
    {
        var f = WithTalent(ThemBones.TalentId);

        f.Cast<ThunderCall>();
        var procs = f.ForceProcs(key => key == ThemBones.ProcKey ? true : null);

        f.Cast<SkullCrusher>();

        var chances = procs.ChancesOf(ThemBones.ProcKey);
        using var check = new Checks(f);
        check.Equal(1.0, f.Damage<SkullCrusher>().Single().CritChance);
        check.Equal(1.0, f.Damage("Thunder Call: Skull Crusher").Single().CritChance);
        check.Equal(1, chances.Count);
        check.Equal(0.3, chances[0]);
    }

    [Fact]
    public void Them_Bones_Only_Affects_Skull_Crusher_When_It_Procs()
    {
        var f = WithTalent(ThemBones.TalentId, crit: 0.1);
        bool proc = false;
        f.ForceProcs(key => key == ThemBones.ProcKey ? proc : null);

        f.Cast<SkullCrusher>();
        proc = true;
        f.Cast<FaceBreaker>();

        using var check = new Checks(f);
        check.Equal(0.1, f.Damage<SkullCrusher>().Single().CritChance);
        check.Equal(0.1, f.Damage<FaceBreaker>().First().CritChance);
    }

    [Theory]
    [InlineData("Thunder Call: Skull Crusher")]
    [InlineData("Thunder Call: Hammer Storm")]
    [InlineData("Chain Lightning")]
    [InlineData("Raging Currents")]
    [InlineData("Raging Tempest")]
    public void Crack_The_Sky_Adds_20_Percent_Crit_Chance_To_Lightning_Damage(string lightning)
    {
        var f = WithTalent(CrackTheSky.TalentId, crit: 0.1);
        f.Set(Hero.SpiritPoints, 100);

        if (lightning is "Raging Currents" or "Raging Tempest") f.Cast<RagingTempest>();
        else f.Cast<ThunderCall>();
        f.Cast<SkullCrusher>();
        f.Cast<HeavyStrike>();
        f.Cast<HammerStorm>();
        f.Cast<ChainLightning>();
        f.Wait(2);
        var hits = f.Damage(lightning);

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal(0.3, h.CritChance, 1e-9));
        Assert.All(f.Damage<SkullCrusher>(), h => Assert.Equal(0.1, h.CritChance, 1e-9));
        Assert.All(f.Damage<HammerStorm>(), h => Assert.Equal(0.1, h.CritChance, 1e-9));
    }

    [Fact(Skip = "Follows the combat logs (Heavy Strike's lightning gets no Crack the Sky), against the tooltip: to check against the game")]
    public void Thunder_Call_Heavy_Strike_Does_Not_Gain_Crack_The_Sky()
    {
        var f = WithTalent(CrackTheSky.TalentId, crit: 0.1);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<ThunderCall>();
        f.Cast<HeavyStrike>();
        f.Wait(2);
        var hits = f.Damage("Thunder Call: Heavy Strike");

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal(0.1, h.CritChance, 1e-9));
    }

    [Fact]
    public void Killing_In_The_Name_Gives_Culling_Strike_50_Percent_Crit_Chance()
    {
        var f = WithTalent(KillingInTheName.TalentId, crit: 0.1);

        f.Cast<CullingStrike>();
        f.Cast<SkullCrusher>();

        using var check = new Checks(f);
        check.Equal(0.6, f.Damage<CullingStrike>()[0].CritChance);
        check.Equal(0.1, f.Damage<SkullCrusher>()[0].CritChance);
    }
}
