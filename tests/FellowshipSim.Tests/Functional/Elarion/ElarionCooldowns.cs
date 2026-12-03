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
        var f = StepFights.Elarion(haste: haste);

        f.Cast(ability);
        AssertSeconds(0.0, f.CompletedAt(ability));
        double end = f.CompletedAt(ability) + cooldown;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void Highwind_Arrow_Charges_Recharge_In_15_Seconds_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Elarion(haste: haste);

        f.Cast<HighwindArrow>();
        double end = f.CompletedAt("Highwind Arrow") + 15.0 / (1 + haste);

        using var check = new Checks(f);
        check.Equal(1 + haste, f.AccelerationRate<HighwindArrow>());
        f.WaitUntil(end - 0.1);
        check.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(end + 0.1);
        check.Equal(3, f.Charges<HighwindArrow>());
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
        var f = StepFights.Elarion(talents: [SkylitGrace.TalentId]);

        f.Cast<SkystridersGrace>();
        for (int i = 0; i < volleys; i++)
        {
            if (i > 0 && overlapping) f.ResetCooldown<StarfallVolley>();
            else if (i > 0) f.WaitUntil(f.CompletedAt("Starfall Volley") + 40.1);
            f.Cast<StarfallVolley>();
        }
        double end = f.CompletedAt("Skystrider's Grace") + 120.0 - volleys * 8.0 * 1.2;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<SkystridersGrace>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<SkystridersGrace>());
    }

    [Theory]
    [InlineData("Celestial Shot")]
    [InlineData("Multishot")]
    public void Skyward_Munitions_Takes_1_Second_Off_Highwind_Arrow_And_Heartseeker_Barrage(string spender)
    {
        var f = StepFights.Elarion(talents: [SkywardMunitions.TalentId]);
        f.ForceProcs(key => key == CelestialShot.ImpetusProcKey ? false : null);

        f.Cast<HighwindArrow>();
        f.Cast<HeartseekerBarrage>();

        f.Cast(spender);
        double arrowEnd = f.CompletedAt("Highwind Arrow") + 15.0 - 1.0;
        double barrageEnd = f.CompletedAt("Heartseeker Barrage") + 20.0 - 1.0;

        using var check = new Checks(f);
        f.WaitUntil(arrowEnd - 0.1);
        check.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(arrowEnd + 0.1);
        check.Equal(3, f.Charges<HighwindArrow>());
        f.WaitUntil(barrageEnd - 0.1);
        check.False(f.IsReady<HeartseekerBarrage>());
        f.WaitUntil(barrageEnd + 0.1);
        check.True(f.IsReady<HeartseekerBarrage>());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void Swift_Reload_Takes_0_5_Seconds_Off_Highwind_Arrow_Per_Hit(int enemies, int hits)
    {
        var f = StepFights.Elarion(enemies: enemies, talents: [SwiftReload.TalentId]);

        f.Cast<HighwindArrow>();
        f.Wait(1.0);
        double end = f.CompletedAt("Highwind Arrow") + 15.0 - 0.5 * hits;

        using var check = new Checks(f);
        check.Equal(hits, f.Damage<HighwindArrow>().Count);
        f.WaitUntil(end - 0.1);
        check.Equal(2, f.Charges<HighwindArrow>());
        f.WaitUntil(end + 0.1);
        check.Equal(3, f.Charges<HighwindArrow>());
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(1, 3)]
    [InlineData(3, 1)]
    public void Rising_Moon_Takes_2_Seconds_Off_Lunarlight_Mark_Per_Highwind_Arrow_Cast(int arrows, int enemies)
    {
        var f = StepFights.Elarion(enemies: enemies, talents: [RisingMoon.TalentId]);

        f.Cast<LunarlightMark>();
        for (int i = 0; i < arrows; i++) f.Cast<HighwindArrow>();
        f.Wait(1.0);
        double end = f.CompletedAt("Lunarlight Mark") + 40.0 - 2.0 * arrows;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<LunarlightMark>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<LunarlightMark>());
    }

    [Theory]
    [InlineData(false, 45.0)]
    [InlineData(true, 35.0)]
    public void Skystriders_Supremacy_Has_A_45_Second_Cooldown_35_With_Fervent_Supremacy(bool fervent, double cooldown)
    {
        var f = StepFights.Elarion(talents: fervent ? [FerventSupremacy.TalentId] : []);

        f.Cast<SkystridersSupremacy>();
        double end = f.CompletedAt("Skystrider's Supremacy") + cooldown;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<SkystridersSupremacy>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<SkystridersSupremacy>());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Repeating_Stars_Takes_1_5_Seconds_Off_Starfall_Volley_Per_Multishot(int enemies)
    {
        var f = StepFights.Elarion(enemies: enemies, talents: [RepeatingStars.TalentId]);

        f.Cast<StarfallVolley>();

        f.Cast<Multishot>();
        double end = f.CompletedAt("Starfall Volley") + 40.0 - 1.5;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<StarfallVolley>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<StarfallVolley>());
    }

    [Fact]
    public void Repeating_Stars_Takes_3_Seconds_Off_Starfall_Volley_Per_Empowered_Multishot()
    {
        var f = StepFights.Elarion(talents: [RepeatingStars.TalentId]);

        f.Cast<StarfallVolley>();
        f.Cast<SkystridersSupremacy>();

        f.Cast<Multishot>();
        double end = f.CompletedAt("Starfall Volley") + 40.0 - 3.0;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<StarfallVolley>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<StarfallVolley>());
    }
}
