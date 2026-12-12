using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionCooldowns
{
    [Theory]
    [InlineData("Heartseeker Barrage", 20.0, 0.0)]
    [InlineData("Heartseeker Barrage", 20.0, 0.3)]
    [InlineData("Starfall Volley", 40.0, 0.0)]
    [InlineData("Starfall Volley", 40.0, 0.3)]
    [InlineData("Skystrider's Grace", 120.0, 0.0)]
    [InlineData("Skystrider's Grace", 120.0, 0.3)]
    public void Each_Cooldown_Lasts_Its_Time_Whatever_Your_Haste(string ability, double cooldown, double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast(ability);
        AssertSeconds(0.0, fight.CompletedAt(ability));
        var end = fight.CompletedAt(ability) + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void Highwind_Arrow_Charges_Recharge_In_15_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast<HighwindArrow>();
        var end = fight.CompletedAt("Highwind Arrow") + 15.0 / (1 + haste);

        using var check = new Checks(fight);
        check.Equal(1 + haste, fight.AccelerationRate<HighwindArrow>());
        fight.WaitUntil(end - 0.1);
        check.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(end + 0.1);
        check.Equal(3, fight.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Skylit_Grace_Takes_9_6_Seconds_Off_Skystriders_Grace_Per_Volley(int volleys, bool overlapping)
    {
        var fight = StepFights.Elarion(talents: [SkylitGrace.TalentId]);

        fight.Cast<SkystridersGrace>();
        for (var i = 0; i < volleys; i++)
        {
            if (i > 0 && overlapping) fight.ResetCooldown<StarfallVolley>();
            else if (i > 0) fight.WaitUntil(fight.CompletedAt("Starfall Volley") + 40.1);
            fight.Cast<StarfallVolley>();
        }
        var end = fight.CompletedAt("Skystrider's Grace") + 120.0 - volleys * 8.0 * 1.2;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<SkystridersGrace>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<SkystridersGrace>());
    }

    [Theory]
    [InlineData("Celestial Shot")]
    [InlineData("Multishot")]
    public void Skyward_Munitions_Takes_1_Second_Off_Highwind_Arrow_And_Heartseeker_Barrage(string spender)
    {
        var fight = StepFights.Elarion(talents: [SkywardMunitions.TalentId]);
        fight.ForceProcs(key => key == CelestialShot.ImpetusProcKey ? false : null);

        fight.Cast<HighwindArrow>();
        fight.Cast<HeartseekerBarrage>();

        fight.Cast(spender);
        var arrowEnd = fight.CompletedAt("Highwind Arrow") + 15.0 - 1.0;
        var barrageEnd = fight.CompletedAt("Heartseeker Barrage") + 20.0 - 1.0;

        using var check = new Checks(fight);
        fight.WaitUntil(arrowEnd - 0.1);
        check.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(arrowEnd + 0.1);
        check.Equal(3, fight.Charges<HighwindArrow>());
        fight.WaitUntil(barrageEnd - 0.1);
        check.False(fight.IsReady<HeartseekerBarrage>());
        fight.WaitUntil(barrageEnd + 0.1);
        check.True(fight.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void Swift_Reload_Takes_0_5_Seconds_Off_Highwind_Arrow_Per_Hit(int enemies, int hits)
    {
        var fight = StepFights.Elarion(enemies: enemies, talents: [SwiftReload.TalentId]);

        fight.Cast<HighwindArrow>();
        fight.Wait(1.0);
        var end = fight.CompletedAt("Highwind Arrow") + 15.0 - 0.5 * hits;

        using var check = new Checks(fight);
        check.Equal(hits, fight.Damage<HighwindArrow>().Count);
        fight.WaitUntil(end - 0.1);
        check.Equal(2, fight.Charges<HighwindArrow>());
        fight.WaitUntil(end + 0.1);
        check.Equal(3, fight.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    public void Rising_Moon_Takes_2_Seconds_Off_Lunarlight_Mark_Per_Highwind_Arrow_Cast(int arrows, int enemies)
    {
        var fight = StepFights.Elarion(enemies: enemies, talents: [RisingMoon.TalentId]);

        fight.Cast<LunarlightMark>();
        for (var i = 0; i < arrows; i++) fight.Cast<HighwindArrow>();
        fight.Wait(1.0);
        var end = fight.CompletedAt("Lunarlight Mark") + 40.0 - 2.0 * arrows;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<LunarlightMark>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<LunarlightMark>());
    }

    [Theory]
    [InlineData(false, 45.0)]
    [InlineData(true, 35.0)]
    public void Skystriders_Supremacy_Has_A_45_Second_Cooldown_35_With_Fervent_Supremacy(bool fervent, double cooldown)
    {
        var fight = StepFights.Elarion(talents: fervent ? [FerventSupremacy.TalentId] : []);

        fight.Cast<SkystridersSupremacy>();
        var end = fight.CompletedAt("Skystrider's Supremacy") + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<SkystridersSupremacy>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<SkystridersSupremacy>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Repeating_Stars_Takes_1_5_Seconds_Off_Starfall_Volley_Per_Multishot(int enemies)
    {
        var fight = StepFights.Elarion(enemies: enemies, talents: [RepeatingStars.TalentId]);

        fight.Cast<StarfallVolley>();

        fight.Cast<Multishot>();
        var end = fight.CompletedAt("Starfall Volley") + 40.0 - 1.5;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<StarfallVolley>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Repeating_Stars_Takes_3_Seconds_Off_Starfall_Volley_Per_Empowered_Multishot()
    {
        var fight = StepFights.Elarion(talents: [RepeatingStars.TalentId]);

        fight.Cast<StarfallVolley>();
        fight.Cast<SkystridersSupremacy>();

        fight.Cast<Multishot>();
        var end = fight.CompletedAt("Starfall Volley") + 40.0 - 3.0;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<StarfallVolley>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<StarfallVolley>());
    }
}
