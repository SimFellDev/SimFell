using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;
using Xunit.Sdk;

namespace FellowshipSim.Tests.Functional;

public class StepDriverTests
{
    [Fact]
    public void Wait_Moves_The_Clock()
    {
        var fight = StepFights.Rime();

        fight.Wait(2.0);

        AssertSeconds(2.0, fight.Seconds());
    }

    [Fact]
    public void An_Instant_Cast_Returns_When_The_Global_Cooldown_Ends()
    {
        var fight = StepFights.Rime();

        fight.Cast<ColdSnap>();

        using var check = new Checks(fight);
        check.Seconds(1.5, fight.Seconds());
        check.True(fight.IsFree);
    }

    [Fact]
    public void A_Cast_As_Long_As_The_Global_Cooldown_Returns_When_Both_End()
    {
        var fight = StepFights.Rime();

        fight.Cast<FrostBolt>();

        using var check = new Checks(fight);
        check.Seconds(1.5, fight.Seconds());
        check.True(fight.IsFree);
    }

    [Fact]
    public void A_Cast_Longer_Than_The_Global_Cooldown_Returns_When_The_Cast_Ends()
    {
        var fight = StepFights.Rime();

        fight.Cast<BurstingIce>();

        using var check = new Checks(fight);
        check.Seconds(2.0, fight.Seconds());
        check.True(fight.IsFree);
    }

    [Fact]
    public void A_Refused_Cast_Throws_And_Does_Not_Move_The_Clock()
    {
        var fight = StepFights.Rime();

        var refusal = Assert.Throws<InvalidOperationException>(() => fight.Cast<GlacialBlast>());

        using var check = new Checks(fight);
        check.True(refusal.Message.Contains("Glacial Blast"), "the message names the ability");
        check.Equal(0.0, fight.Seconds());
    }

    [Fact]
    public void TryCast_Returns_The_Reason_For_A_Refusal()
    {
        var fight = StepFights.Rime();

        var attempt = fight.TryCast<GlacialBlast>();

        using var check = new Checks(fight);
        check.False(attempt.Succeeded);
        check.False(string.IsNullOrEmpty(attempt.Reason));
    }

    [Fact]
    public void Events_Record_A_Cast_Start_Then_Its_Completion()
    {
        var fight = StepFights.Rime();

        fight.Cast<BurstingIce>();

        var casts = fight.Events.Where(e => e.Kind is StepEventKind.CastStarted or StepEventKind.CastCompleted).ToList();

        using var check = new Checks(fight);
        check.Equal(2, casts.Count);
        check.True(casts[0].Kind == StepEventKind.CastStarted, "the start comes first");
        check.Seconds(0.0, casts[0].Time.TotalSeconds);
        check.Seconds(2.0, casts[1].Time.TotalSeconds);
    }

    [Fact]
    public void ResetCooldown_Makes_The_Ability_Ready_At_Once()
    {
        var fight = StepFights.Rime();

        fight.Cast<BurstingIce>();
        fight.Cast<ColdSnap>();
        fight.Cast<ColdSnap>();

        fight.ResetCooldown<BurstingIce>();
        fight.ResetCooldown<ColdSnap>();

        using var check = new Checks(fight);
        check.True(fight.IsReady<BurstingIce>());
        check.Equal(2, fight.Charges<ColdSnap>());
    }

    [Fact]
    public void StartCast_Returns_As_The_Cast_Starts_And_Wait_Lets_It_Complete()
    {
        var fight = StepFights.Rime();

        var attempt = fight.StartCast<BurstingIce>();

        using var check = new Checks(fight);
        check.True(attempt.Succeeded);
        check.Equal(0.0, fight.Seconds());
        check.False(fight.IsFree);
        check.Equal(0, fight.CastsCompleted("Bursting Ice").Count);
        fight.Wait(1.0);
        check.False(fight.TryCast<FrostBolt>().Succeeded, "a cast tried during it is refused");
        fight.Wait(1.1);
        check.Equal(1, fight.CastsCompleted("Bursting Ice").Count);
    }

    [Fact]
    public void Remove_Takes_An_Aura_Off()
    {
        var fight = StepFights.Rime();
        fight.Apply(IceBlitz.Buff);

        fight.Remove(IceBlitz.Buff);

        Assert.False(fight.Has(IceBlitz.Buff));
    }

    [Fact]
    public void AccelerationRate_Is_1_With_Nothing_Speeding_The_Cooldown_Up()
    {
        var fight = StepFights.Rime();

        fight.Cast<BurstingIce>();

        Assert.Equal(1.0, fight.AccelerationRate<BurstingIce>());
    }

    [Fact]
    public void Checks_Reports_Every_Failed_Check_With_Its_Expression_And_Time()
    {
        var fight = StepFights.Rime();
        var check = new Checks(fight);

        check.True(fight.Seconds() > 1);
        check.Equal(3, fight.Seconds());
        check.Equal(0, fight.Seconds());

        var failure = Assert.Throws<XunitException>(check.Dispose);
        Assert.Contains("2 check(s) failed", failure.Message);
        Assert.Contains("fight.Seconds() > 1 is false", failure.Message);
        Assert.Contains("fight.Seconds() is 0, expected 3", failure.Message);
        Assert.Contains("at 0.000s", failure.Message);
    }

    [Fact]
    public void Checks_With_No_Failure_Does_Not_Throw()
    {
        var check = new Checks();

        check.True(true);
        check.Ratio(1.2, 1.2004);

        check.Dispose();
    }

    [Fact]
    public void A_Forced_Crit_Applies_To_That_Cast_Only()
    {
        var noCritScenario = StepFights.Rime();

        noCritScenario.Cast<FrostBolt>(crit: true);
        noCritScenario.Cast<FrostBolt>();

        var alwaysCritScenario = StepFights.Rime(crit: 1.0);

        alwaysCritScenario.Cast<FrostBolt>(crit: false);

        using var check = new Checks();
        check.True(noCritScenario.Damage<FrostBolt>()[0].IsCrit, "the forced bolt crits");
        check.False(noCritScenario.Damage<FrostBolt>()[1].IsCrit, "the next bolt is not forced");
        check.False(alwaysCritScenario.Damage<FrostBolt>().Single().IsCrit, "the bolt forced not to crit");
    }

    [Fact]
    public void Without_Damage_Spread_The_Same_Hit_Deals_The_Same_Damage()
    {
        var spreadScenario = StepFights.Rime();
        for (var i = 0; i < 5; i++) spreadScenario.Cast<FrostBolt>();

        var noSpreadScenario = StepFights.Rime().WithoutDamageSpread();
        for (var i = 0; i < 5; i++) noSpreadScenario.Cast<FrostBolt>();

        using var check = new Checks();
        check.True(spreadScenario.Damage<FrostBolt>().Select(hit => hit.Value).Distinct().Count() > 1, "the spread varies the damage");
        check.Equal(1, noSpreadScenario.Damage<FrostBolt>().Select(hit => hit.Value).Distinct().Count(), what: "distinct damage values");
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void A_Forced_Proc_Happens_As_Forced_And_Its_Chance_Is_Recorded(bool forced, int stacks)
    {
        var fight = StepFights.Rime(talents: [FrostweaversWrath.TalentId]);
        var procs = fight.ForceProcs(key => key == FrostweaversWrath.ProcKey ? forced : null);

        fight.Cast<ColdSnap>();

        using var check = new Checks(fight);
        check.Equal(stacks, fight.Stacks(FrostweaversWrath.Buff));
        check.Equal(1, procs.ChancesOf(FrostweaversWrath.ProcKey).Count, what: "rolls recorded");
    }
}
