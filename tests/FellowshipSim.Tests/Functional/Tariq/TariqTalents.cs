using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqTalents
{
    private static StepDriver WithTalent(int talent, int enemies = 1, double crit = 0)
    {
        var fight = StepFights.Tariq(enemies: enemies, talents: [talent], crit: crit);
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);
        return fight;
    }

    private static double PlainHit<T>() where T : Ability
    {
        var fight = StepFights.Tariq().WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.SetHealth(0.2);
        fight.Cast<T>();
        return fight.Damage<T>().First().Value;
    }

    private static double ReadyAt<T>(StepDriver fight) where T : Ability =>
        fight.Seconds() + fight.Hero.GetCooldownRemains(fight.Ability<T>(), fight.Now);

    [Fact]
    public void Left_Hand_Path_Gives_Face_Breaker_40_Percent_Crit_Chance()
    {
        var fight = WithTalent(LeftHandPath.TalentId, crit: 0.1);

        fight.Cast<FaceBreaker>();
        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Equal(0.5, fight.Damage<FaceBreaker>()[0].CritChance);
        check.Equal(0.1, fight.Damage<SkullCrusher>()[0].CritChance);
    }

    [Fact]
    public void Ride_The_Lightning_Gives_5_Percent_Haste_During_Thunder_Call()
    {
        var fight = WithTalent(RideTheLightning.TalentId);

        fight.Cast<ThunderCall>();
        var end = fight.CompletedAt("Thunder Call") + 21;

        fight.WaitUntil(end - 0.1);
        Assert.Equal(0.05, fight.Haste(), 1e-9);
        fight.WaitUntil(end + 0.1);
        Assert.Equal(0.0, fight.Haste(), 1e-9);
    }

    [Fact]
    public void Ride_The_Lightning_Generates_About_30_Fury_Over_Thunder_Call()
    {
        var fight = StepFights.Tariq(talents: [RideTheLightning.TalentId]);

        fight.Cast<ThunderCall>();
        var end = fight.CompletedAt("Thunder Call") + 21;
        fight.WaitUntil(end + 0.1);
        var furyAtTheEnd = fight.Amount(Tariq.Fury);
        fight.WaitUntil(end + 4.1);

        using var check = new Checks(fight);
        check.True(furyAtTheEnd >= 30.0 && furyAtTheEnd <= 31.7);
        check.Equal(furyAtTheEnd, fight.Amount(Tariq.Fury));
    }

    [Fact]
    public void Ride_The_Lightning_Generates_Fury_During_Raging_Tempest()
    {
        var fight = StepFights.Tariq(talents: [RideTheLightning.TalentId]);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        var end = fight.CompletedAt("Raging Tempest") + 20;

        fight.WaitUntil(end - 15);
        Assert.True(fight.Amount(Tariq.Fury) > 5);

        fight.WaitUntil(end + 0.1);
        var furyAtTheEnd = fight.Amount(Tariq.Fury);
        fight.WaitUntil(end + 5.1);
        Assert.Equal(furyAtTheEnd, fight.Amount(Tariq.Fury), 1e-9);
    }

    [Fact]
    public void Bloodline_And_Ride_The_Lightning_Both_Give_Fury_During_Thunder_Call()
    {
        var bloodlineScenario = StepFights.Tariq(talents: [Bloodline.TalentId]);

        bloodlineScenario.Cast<ThunderCall>();
        bloodlineScenario.Wait(10.05);
        var bloodlineFury = bloodlineScenario.Amount(Tariq.Fury);

        var bothScenario = StepFights.Tariq(talents: [Bloodline.TalentId, RideTheLightning.TalentId]);

        bothScenario.Cast<ThunderCall>();
        bothScenario.Wait(10.05);
        var bothFury = bothScenario.Amount(Tariq.Fury);

        Assert.True(bothFury - bloodlineFury > 10, $"{bothFury} against {bloodlineFury}");
    }

    [Fact]
    public void Square_Hammer_Stacks_With_Heavy_Strike_Up_To_5_For_20_Seconds()
    {
        var fight = WithTalent(SquareHammer.TalentId);

        fight.Cast<HeavyStrike>();
        Assert.Equal(1, fight.Stacks(SquareHammer.Stacks));

        fight.Apply(SquareHammer.Stacks, stacks: 5);
        fight.CastWhenReady("Heavy Strike");
        var cast = fight.CompletedAt("Heavy Strike");
        Assert.Equal(5, fight.Stacks(SquareHammer.Stacks));

        var end = cast + 20;
        fight.WaitUntil(end - 0.1);
        Assert.Equal(5, fight.Stacks(SquareHammer.Stacks));
        fight.WaitUntil(end + 0.1);
        Assert.Equal(0, fight.Stacks(SquareHammer.Stacks));
    }

    [Theory]
    [InlineData("Skull Crusher")]
    [InlineData("Hammer Storm")]
    public void Square_Hammer_Is_Consumed_By_The_Next_Spender_And_Shortens_Thunder_Call(string spender)
    {
        var fight = WithTalent(SquareHammer.TalentId);

        fight.Cast<ThunderCall>();
        fight.Apply(SquareHammer.Stacks, stacks: 3);

        fight.Cast(spender);

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(SquareHammer.Stacks));
        check.Equal(42.0, ReadyAt<ThunderCall>(fight), 0.002);
    }

    [Fact]
    public void Square_Hammer_Gives_8_Percent_Expertise_For_4_Seconds_When_Consumed()
    {
        var plainDamage = PlainHit<SkullCrusher>();
        var fight = WithTalent(SquareHammer.TalentId).WithoutDamageSpread();
        fight.Apply(SquareHammer.Stacks, stacks: 2);
        Assert.Equal(0.0, fight.Expertise(), 1e-9);

        fight.Cast<SkullCrusher>();
        var end = fight.CompletedAt("Skull Crusher") + 4;

        AssertRatio(1.08, fight.Damage<SkullCrusher>().First().Value / plainDamage);
        Assert.Equal(0.08, fight.Expertise(), 1e-9);
        fight.WaitUntil(end - 0.1);
        Assert.Equal(0.08, fight.Expertise(), 1e-9);
        fight.WaitUntil(end + 0.1);
        Assert.Equal(0.0, fight.Expertise(), 1e-9);
    }

    [Fact]
    public void Square_Hammer_Does_Nothing_Without_Stacks()
    {
        var fight = WithTalent(SquareHammer.TalentId);

        fight.Cast<ThunderCall>();

        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Equal(0.0, fight.Expertise());
        check.Equal(45.0, ReadyAt<ThunderCall>(fight), 0.002);
    }

    [Fact]
    public void High_Road_Gives_20_Fury_When_Leap_Smash_Hits()
    {
        var fight = WithTalent(HighRoad.TalentId, enemies: 3);
        fight.Set(Tariq.Fury, 0);

        fight.Cast<LeapSmash>();
        Assert.Equal(0, fight.Amount(Tariq.Fury));
        fight.Wait(0.5);

        Assert.Equal(new[] { 20.0 }, fight.Gains("Fury").Select(gain => gain.Value));
    }

    [Fact]
    public void High_Road_Shortens_Leap_Smash_By_10_Seconds_When_It_Hits_Nothing()
    {
        var fight = WithTalent(HighRoad.TalentId);
        fight.Set(Tariq.Fury, 0);
        fight.Defeat(fight.Enemy);

        fight.Cast<LeapSmash>();
        fight.Wait(0.5);

        using var check = new Checks(fight);
        check.Equal(10.0, ReadyAt<LeapSmash>(fight), 0.002);
        check.Equal(0, fight.Gains("Fury").Count);
    }

    [Fact]
    public void Blood_And_Thunder_Casts_A_Free_Chain_Lightning_With_Heavy_Strike()
    {
        var fight = WithTalent(BloodAndThunder.TalentId);

        fight.Cast<ThunderCall>();
        var procs = fight.ForceProcs(key => key == BloodAndThunder.ProcKey ? true : null);

        fight.Cast<HeavyStrike>();
        fight.Wait(1);

        var chances = procs.ChancesOf(BloodAndThunder.ProcKey);
        using var check = new Checks(fight);
        check.Equal(6, fight.Damage<ChainLightning>().Count);
        check.True(fight.TryCast<ChainLightning>().Succeeded);
        check.Equal(1, chances.Count);
        check.Equal(0.2, chances[0]);
    }

    [Fact]
    public void Blood_And_Thunder_Does_Nothing_When_It_Does_Not_Proc()
    {
        var fight = WithTalent(BloodAndThunder.TalentId);

        fight.Cast<ThunderCall>();
        fight.ForceProcs(key => key == BloodAndThunder.ProcKey ? false : null);

        fight.Cast<HeavyStrike>();
        fight.Wait(1);

        Assert.Empty(fight.Damage<ChainLightning>());
    }

    [Fact(Skip = "Whether a free Chain Lightning needs Thunder Call is not known: to check in game")]
    public void Blood_And_Thunder_Chain_Lightning_Works_Without_Thunder_Call()
    {
        var fight = WithTalent(BloodAndThunder.TalentId);
        fight.ForceProcs(key => key == BloodAndThunder.ProcKey ? true : null);

        fight.Cast<HeavyStrike>();
        fight.Wait(1);

        Assert.Equal(6, fight.Damage<ChainLightning>().Count);
    }

    [Fact]
    public void Bloodline_Generates_1_Fury_Every_Second_In_Combat()
    {
        var fight = WithTalent(Bloodline.TalentId);
        fight.Set(Tariq.Fury, 0);

        fight.Wait(10.05);

        using var check = new Checks(fight);
        check.Equal(10, fight.Amount(Tariq.Fury));
        foreach (var gain in fight.Gains("Fury")) check.Equal(1.0, gain.Value, what: $"the gain at {gain.Time.TotalSeconds:F3}s");
    }

    [Fact]
    public void Bloodline_Generates_No_Fury_Out_Of_Combat()
    {
        var fight = StepFights.Tariq(enemies: 0, talents: [Bloodline.TalentId]);

        fight.Wait(10);

        Assert.Equal(0, fight.Amount(Tariq.Fury));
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
        var fight = StepFights.Tariq(enemies: 3, talents: [Thunderstruck.TalentId, TheMotherload.TalentId]);
        fight.Set(Tariq.Fury, 100);

        fight.Cast<ThunderCall>();

        fight.Cast<ChainLightning>();
        var hits = fight.Damage<ChainLightning>();

        Assert.Equal(9, hits.Count);
        Assert.Equal(new[] { 1.0, 1.5, 2.0, 2.0, 2.0, 2.0, 2.0, 2.0, 2.0 }, hits.Select(h => h.Value / hits[0].Value).ToArray(),
            (a, b) => Math.Abs(a - b) < RatioTolerance);
    }

    [Fact]
    public void Mouth_For_War_Gives_A_Stack_Of_Focused_Wrath_Per_Leap_Smash()
    {
        var fight = WithTalent(MouthForWar.TalentId, enemies: 3);

        fight.Cast<LeapSmash>();
        Assert.Equal(0, fight.Stacks(FocusedWrath.Buff));
        fight.Wait(0.5);
        Assert.Equal(1, fight.Stacks(FocusedWrath.Buff));

        fight.ResetCooldown<LeapSmash>();
        fight.Cast<LeapSmash>();
        fight.Wait(0.5);
        Assert.Equal(2, fight.Stacks(FocusedWrath.Buff));
    }

    [Fact]
    public void A_Stack_From_Mouth_For_War_Makes_The_Next_Skull_Crusher_Cheaper()
    {
        var fight = WithTalent(MouthForWar.TalentId);

        fight.Cast<LeapSmash>();
        fight.Wait(0.5);

        fight.Cast<SkullCrusher>();

        Assert.Equal([12.0], fight.Spends("Fury").Select(spend => spend.Value));
    }

    [Fact]
    public void Thunderstruck_Adds_3_Bounces_To_Chain_Lightning()
    {
        var fight = WithTalent(Thunderstruck.TalentId);
        fight.Set(Tariq.Fury, 0);

        fight.Cast<ThunderCall>();

        fight.Cast<ChainLightning>();
        var hits = fight.Damage<ChainLightning>();

        using var check = new Checks(fight);
        check.Equal(9, hits.Count);
        check.Equal(10.8, fight.Amount(Tariq.Fury), 1e-6);
    }

    [Fact]
    public void Pneuma_Gives_A_Spirit_Point_With_Each_Culling_Strike()
    {
        var fight = WithTalent(Pneuma.TalentId);
        fight.Set(Tariq.Fury, 20);

        var before = fight.Amount(Hero.SpiritPoints);
        fight.Cast<CullingStrike>();
        Assert.Equal(1, fight.Amount(Hero.SpiritPoints) - before, 1e-9);

        fight.Wait(6);
        fight.Set(Tariq.Fury, 0);
        before = fight.Amount(Hero.SpiritPoints);
        fight.Cast<CullingStrike>();
        Assert.Equal(1, fight.Amount(Hero.SpiritPoints) - before, 1e-9);
    }

    [Fact]
    public void Sledgehammer_Deals_10_Percent_Of_Skull_Crusher_To_Enemies_Near()
    {
        var fight = WithTalent(Sledgehammer.TalentId, enemies: 3, crit: 0.5).WithoutDamageSpread();

        fight.Cast<SkullCrusher>();
        var hit = fight.Damage<SkullCrusher>().Single();
        var splashes = fight.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.DoesNotContain(splashes, s => s.Target == fight.Enemy.Name);
        Assert.All(splashes, s =>
        {
            AssertRatio(0.1, s.Value / hit.Value);
            Assert.Equal(0.0, s.CritChance, 1e-9);
        });
    }

    [Fact]
    public void Sledgehammer_Does_Not_Splash_The_Thunder_Bolt()
    {
        var fight = WithTalent(Sledgehammer.TalentId, enemies: 3).WithoutDamageSpread();

        fight.Cast<ThunderCall>();

        fight.Cast<SkullCrusher>();
        var physicalHit = fight.Damage<SkullCrusher>().First().Value;
        var splashes = fight.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.All(splashes, s => AssertRatio(0.1, s.Value / physicalHit));
    }

    [Fact]
    public void Sledgehammer_Falls_Off_Beyond_8_Enemies()
    {
        double Splash(int enemies)
        {
            var fight = WithTalent(Sledgehammer.TalentId, enemies: enemies).WithoutDamageSpread();
            fight.Cast<SkullCrusher>();
            return fight.Damage("Sledgehammer")[0].Value;
        }

        AssertRatio(Math.Sqrt(8.0 / 12), Splash(13) / Splash(9));
    }

    [Fact]
    public void Sledgehammer_Takes_A_Tenth_Of_The_Boosted_Hit()
    {
        var fight = StepFights.Tariq(enemies: 3, talents: [Sledgehammer.TalentId, ThemBones.TalentId]).WithoutDamageSpread();
        fight.Set(Tariq.Fury, 100);
        fight.ForceProcs(key => key == ThemBones.ProcKey ? true : null);

        fight.Cast<FocusedWrath>();

        fight.Cast<SkullCrusher>();
        var hit = fight.Damage<SkullCrusher>().Single();
        var splashes = fight.Damage("Sledgehammer");

        Assert.Equal(2, splashes.Count);
        Assert.All(splashes, s => AssertRatio(0.1, s.Value / hit.Value));
    }

    [Fact]
    public void Far_Beyond_Driven_Gives_1_5_Percent_Spirit_Per_Heavy_Strike_Up_To_5_For_20_Seconds()
    {
        var fight = WithTalent(FarBeyondDriven.TalentId);

        fight.Cast<HeavyStrike>();
        Assert.Equal(0.015, fight.Spirit(), 1e-9);

        fight.Apply(FarBeyondDriven.Buff, stacks: 5);
        fight.CastWhenReady("Heavy Strike");
        var cast = fight.CompletedAt("Heavy Strike");
        Assert.Equal(5, fight.Stacks(FarBeyondDriven.Buff));
        Assert.Equal(0.075, fight.Spirit(), 1e-9);

        var end = cast + 20;
        fight.WaitUntil(end - 0.1);
        Assert.Equal(0.075, fight.Spirit(), 1e-9);
        fight.WaitUntil(end + 0.1);
        Assert.Equal(0.0, fight.Spirit(), 1e-9);
    }

    [Fact]
    public void Kill_Em_All_Resets_Heavy_Strike_And_Gives_2_Stacks_For_8_Seconds()
    {
        var fight = WithTalent(KillEmAll.TalentId);
        var proc = false;
        var procs = fight.ForceProcs(key => key == KillEmAll.ProcKey ? proc : null);

        fight.Cast<HeavyStrike>();
        Assert.False(fight.TryCast<HeavyStrike>().Succeeded);
        fight.Cast<ThunderCall>();
        fight.Cast<FocusedWrath>();
        Assert.DoesNotContain(procs.Rolls.Skip(1), r => r.Key == KillEmAll.ProcKey);

        proc = true;
        fight.Cast<WildSwing>();

        Assert.Equal(2, fight.Stacks(KillEmAll.Buff));
        Assert.Equal(0.1, procs.ChancesOf(KillEmAll.ProcKey).Last(), 1e-9);
        Assert.Equal(0.0, fight.Hero.GetCooldownRemains(fight.Hero.GetAbility("Heavy Strike")!, fight.Now), 1e-9);
        var end = fight.CompletedAt("Wild Swing") + 8;
        fight.WaitUntil(end - 0.1);
        Assert.Equal(2, fight.Stacks(KillEmAll.Buff));
        fight.WaitUntil(end + 0.1);
        Assert.Equal(0, fight.Stacks(KillEmAll.Buff));
    }

    [Fact]
    public void Kill_Em_All_Makes_The_Next_Two_Heavy_Strikes_Deal_150_Percent_More()
    {
        var plainDamage = PlainHit<HeavyStrike>();
        var fight = WithTalent(KillEmAll.TalentId).WithoutDamageSpread();
        fight.ForceProcs(key => key == KillEmAll.ProcKey ? false : null);
        fight.Apply(KillEmAll.Buff, stacks: 2);

        fight.Cast<HeavyStrike>();
        Assert.Equal(1, fight.Stacks(KillEmAll.Buff));
        fight.CastWhenReady("Heavy Strike");
        Assert.Equal(0, fight.Stacks(KillEmAll.Buff));
        fight.CastWhenReady("Heavy Strike");

        var hits = fight.Ticks(HeavyStrike.TargetEffectId);
        using var check = new Checks(fight);
        check.Ratio(2.5, hits[0].Value / plainDamage);
        check.Ratio(2.5, hits[1].Value / plainDamage);
        check.Ratio(1.0, hits[2].Value / plainDamage);
    }

    [Fact]
    public void Kill_Em_All_Makes_The_Heavy_Strike_Cooldown_Recover_2_6_Times_As_Fast()
    {
        var fight = WithTalent(KillEmAll.TalentId);
        fight.ForceProcs(key => key == KillEmAll.ProcKey ? false : null);
        fight.Apply(KillEmAll.Buff, stacks: 2);

        fight.Cast<HeavyStrike>();
        Assert.Equal(1, fight.Stacks(KillEmAll.Buff));
        var end = fight.CompletedAt("Heavy Strike") + 8.0 / 2.6;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<HeavyStrike>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<HeavyStrike>());
    }

    [Fact]
    public void A_Heavy_Strike_Triggers_All_Its_Talents()
    {
        var fight = StepFights.Tariq(talents: [SquareHammer.TalentId, FarBeyondDriven.TalentId, KillEmAll.TalentId, BloodAndThunder.TalentId]);
        fight.Set(Tariq.Fury, 100);
        var procs = fight.ForceProcs(key => key == KillEmAll.ProcKey || key == BloodAndThunder.ProcKey ? false : null);

        fight.Cast<HeavyStrike>();

        using var check = new Checks(fight);
        check.Equal(1, fight.Stacks(SquareHammer.Stacks));
        check.Equal(1, fight.Stacks(FarBeyondDriven.Buff));
        check.Equal(0, procs.ChancesOf(KillEmAll.ProcKey).Count);
        check.Equal(1, procs.ChancesOf(BloodAndThunder.ProcKey).Count);
    }

    [Fact]
    public void Ace_Of_Spades_Gives_Chain_Lightning_2_Charges()
    {
        var fight = WithTalent(AceOfSpades.TalentId);

        fight.Cast<ThunderCall>();
        fight.ForceProcs(key => key == AceOfSpades.ProcKey ? false : null);

        fight.Cast<ChainLightning>();
        var end = fight.CompletedAt("Chain Lightning") + 8;
        fight.Cast<ChainLightning>();
        Assert.False(fight.TryCast<ChainLightning>().Succeeded);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.TryCast<ChainLightning>().Succeeded);
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.TryCast<ChainLightning>().Succeeded);
    }

    [Fact]
    public void Ace_Of_Spades_Casts_A_Free_Chain_Lightning_At_3_Procs_Per_Minute()
    {
        var fight = WithTalent(AceOfSpades.TalentId);
        var procs = fight.ForceProcs(key => key == AceOfSpades.ProcKey ? true : null);
        fight.Wait(10);

        fight.Cast<SkullCrusher>();
        fight.Wait(1);

        var chances = procs.ChancesOf(AceOfSpades.ProcKey);
        Assert.Single(chances);
        Assert.Equal(3.0 * 10 / 60, chances[0], 1e-9);
        Assert.Equal(6, fight.Damage<ChainLightning>().Count);

        fight.Cast<ThunderCall>();
        fight.Cast<ChainLightning>();
        Assert.True(fight.TryCast<ChainLightning>().Succeeded);
    }

    [Fact(Skip = "Whether Ace of Spades rolls for thunder bolts and each Hammer Storm spin separately is not known: to check in game")]
    public void Ace_Of_Spades_Rolls_For_Every_Damage_Dealt_By_Skull_Crusher_And_Hammer_Storm()
    {
        var fight = WithTalent(AceOfSpades.TalentId);
        var procs = fight.ForceProcs(key => key == AceOfSpades.ProcKey ? false : null);

        fight.Cast<ThunderCall>();
        fight.Cast<SkullCrusher>();
        Assert.Equal(2, procs.ChancesOf(AceOfSpades.ProcKey).Count);

        fight.Cast<HammerStorm>();
        fight.Wait(1.5);

        Assert.Equal(2 + 6, procs.ChancesOf(AceOfSpades.ProcKey).Count);
    }

    [Fact]
    public void Ace_Of_Spades_Free_Chain_Lightning_Has_Thunderstruck_Bounces()
    {
        var fight = StepFights.Tariq(talents: [AceOfSpades.TalentId, Thunderstruck.TalentId]);
        fight.Set(Tariq.Fury, 100);
        fight.ForceProcs(key => key == AceOfSpades.ProcKey ? true : null);
        fight.Wait(10);

        fight.Cast<SkullCrusher>();
        fight.Wait(1);

        Assert.Equal(9, fight.Damage<ChainLightning>().Count);
    }

    [Fact]
    public void Schism_Makes_The_Next_Other_Spender_Deal_150_Percent_More()
    {
        var plainStormDamage = PlainHit<HammerStorm>();
        var plainCrusherDamage = PlainHit<SkullCrusher>();
        var fight = WithTalent(Schism.TalentId).WithoutDamageSpread();
        fight.Set(Tariq.Fury, 200);
        var procs = fight.ForceProcs(key => key == Schism.SkullCrusherProcKey || key == Schism.HammerStormProcKey ? true : null);

        fight.Cast<SkullCrusher>();
        Assert.Equal(1, fight.Stacks(Schism.HammerStormBuff));
        fight.Cast<HammerStorm>();
        Assert.Equal(1, fight.Stacks(Schism.SkullCrusherBuff));
        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Ratio(2.5, fight.Damage<HammerStorm>()[0].Value / plainStormDamage);
        check.Ratio(2.5, fight.Damage<SkullCrusher>()[1].Value / plainCrusherDamage);
        check.Equal(3, procs.ChancesOf(Schism.SkullCrusherProcKey).Count + procs.ChancesOf(Schism.HammerStormProcKey).Count);
    }

    [Fact]
    public void Schism_Has_Bad_Luck_Protection()
    {
        var step = BadLuckProtection.StepFor(0.35);
        var fight = WithTalent(Schism.TalentId);
        var roll = 0;
        var procs = fight.ForceProcs(key => key == Schism.HammerStormProcKey ? ++roll == 3 : null);

        for (var i = 0; i < 4; i++)
        {
            fight.Set(Tariq.Fury, 100);
            fight.CastWhenReady("Skull Crusher");
        }

        var chances = procs.ChancesOf(Schism.HammerStormProcKey);
        using var check = new Checks(fight);
        check.Equal(4, chances.Count);
        check.Equal(step, chances[0]);
        check.Equal(2 * step, chances[1]);
        check.Equal(3 * step, chances[2]);
        check.Equal(step, chances[3]);
    }

    [Fact]
    public void Schism_Stacks_Up_To_2()
    {
        var fight = WithTalent(Schism.TalentId);
        fight.ForceProcs(key => key == Schism.HammerStormProcKey ? true : null);

        fight.Cast<SkullCrusher>();
        fight.Cast<SkullCrusher>();
        fight.Cast<SkullCrusher>();

        Assert.Equal(2, fight.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Schism_Does_Not_Boost_The_Same_Spender()
    {
        var fight = WithTalent(Schism.TalentId);
        fight.ForceProcs(key => key == Schism.SkullCrusherProcKey || key == Schism.HammerStormProcKey ? true : null);

        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(Schism.SkullCrusherBuff));
        check.Equal(1, fight.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Focused_Wrath_And_Schism_Multiply_On_One_Skull_Crusher()
    {
        var plainDamage = PlainHit<SkullCrusher>();
        var fight = WithTalent(Schism.TalentId).WithoutDamageSpread();
        fight.ForceProcs(key => key == Schism.SkullCrusherProcKey || key == Schism.HammerStormProcKey ? false : null);
        fight.Apply(Schism.SkullCrusherBuff);

        fight.Cast<FocusedWrath>();

        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Ratio(1.1 * 2.5, fight.Damage<SkullCrusher>().First().Value / plainDamage);
        check.Equal(0, fight.Stacks(Schism.SkullCrusherBuff));
        check.Equal(1, fight.Stacks(FocusedWrath.Buff));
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
        schismScenario.ForceProcs(key => key == Schism.SkullCrusherProcKey || key == Schism.HammerStormProcKey ? false : null);
        schismScenario.Apply(Schism.HammerStormBuff);

        schismScenario.Cast<HammerStorm>();
        schismScenario.Wait(1.5);
        var schismSpins = schismScenario.Damage<HammerStorm>();

        using var check = new Checks(schismScenario);
        for (var i = 0; i < 3; i++) check.Ratio(2.5, schismSpins[i].Value / plainSpins[i].Value, what: $"spin {i + 1} over the plain one");
        check.Equal(0, schismScenario.Stacks(Schism.HammerStormBuff));
    }

    [Fact]
    public void Them_Bones_Adds_100_Percent_Crit_Chance_To_Skull_Crusher_And_Its_Thunder_Bolt()
    {
        var fight = WithTalent(ThemBones.TalentId);

        fight.Cast<ThunderCall>();
        var procs = fight.ForceProcs(key => key == ThemBones.ProcKey ? true : null);

        fight.Cast<SkullCrusher>();

        var chances = procs.ChancesOf(ThemBones.ProcKey);
        using var check = new Checks(fight);
        check.Equal(1.0, fight.Damage<SkullCrusher>().Single().CritChance);
        check.Equal(1.0, fight.Damage("Thunder Call: Skull Crusher").Single().CritChance);
        check.Equal(1, chances.Count);
        check.Equal(0.3, chances[0]);
    }

    [Fact]
    public void Them_Bones_Only_Affects_Skull_Crusher_When_It_Procs()
    {
        var fight = WithTalent(ThemBones.TalentId, crit: 0.1);
        var proc = false;
        fight.ForceProcs(key => key == ThemBones.ProcKey ? proc : null);

        fight.Cast<SkullCrusher>();
        proc = true;
        fight.Cast<FaceBreaker>();

        using var check = new Checks(fight);
        check.Equal(0.1, fight.Damage<SkullCrusher>().Single().CritChance);
        check.Equal(0.1, fight.Damage<FaceBreaker>().First().CritChance);
    }

    [Theory]
    [InlineData("Thunder Call: Skull Crusher")]
    [InlineData("Thunder Call: Hammer Storm")]
    [InlineData("Chain Lightning")]
    [InlineData("Raging Currents")]
    [InlineData("Raging Tempest")]
    public void Crack_The_Sky_Adds_20_Percent_Crit_Chance_To_Lightning_Damage(string lightning)
    {
        var fight = WithTalent(CrackTheSky.TalentId, crit: 0.1);
        fight.Set(Hero.SpiritPoints, 100);

        if (lightning is "Raging Currents" or "Raging Tempest") fight.Cast<RagingTempest>();
        else fight.Cast<ThunderCall>();
        fight.Cast<SkullCrusher>();
        fight.Cast<HeavyStrike>();
        fight.Cast<HammerStorm>();
        fight.Cast<ChainLightning>();
        fight.Wait(2);
        var hits = fight.Damage(lightning);

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal(0.3, h.CritChance, 1e-9));
        Assert.All(fight.Damage<SkullCrusher>(), h => Assert.Equal(0.1, h.CritChance, 1e-9));
        Assert.All(fight.Damage<HammerStorm>(), h => Assert.Equal(0.1, h.CritChance, 1e-9));
    }

    [Fact(Skip = "Follows the combat logs (Heavy Strike's lightning gets no Crack the Sky), against the tooltip: to check against the game")]
    public void Thunder_Call_Heavy_Strike_Does_Not_Gain_Crack_The_Sky()
    {
        var fight = WithTalent(CrackTheSky.TalentId, crit: 0.1);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<ThunderCall>();
        fight.Cast<HeavyStrike>();
        fight.Wait(2);
        var hits = fight.Damage("Thunder Call: Heavy Strike");

        Assert.NotEmpty(hits);
        Assert.All(hits, h => Assert.Equal(0.1, h.CritChance, 1e-9));
    }

    [Fact]
    public void Killing_In_The_Name_Gives_Culling_Strike_50_Percent_Crit_Chance()
    {
        var fight = WithTalent(KillingInTheName.TalentId, crit: 0.1);

        fight.Cast<CullingStrike>();
        fight.Cast<SkullCrusher>();

        using var check = new Checks(fight);
        check.Equal(0.6, fight.Damage<CullingStrike>()[0].CritChance);
        check.Equal(0.1, fight.Damage<SkullCrusher>()[0].CritChance);
    }
}
