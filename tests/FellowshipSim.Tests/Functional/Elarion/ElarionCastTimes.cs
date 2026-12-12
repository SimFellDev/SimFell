using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionCastTimes
{
    [Theory]
    [InlineData("Focused Shot", 1.5, 0.0)]
    [InlineData("Focused Shot", 1.5, 0.2)]
    [InlineData("Focused Shot", 1.5, 0.5)]
    [InlineData("Highwind Arrow", 2.0, 0.0)]
    [InlineData("Highwind Arrow", 2.0, 0.2)]
    [InlineData("Highwind Arrow", 2.0, 0.5)]
    public void A_Cast_Takes_Its_Cast_Time_Over_1_Plus_Haste(string ability, double castTime, double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast(ability);

        AssertSeconds(castTime / (1 + haste), fight.Seconds());
    }

    [Theory]
    [InlineData("Celestial Shot", 0.0)]
    [InlineData("Celestial Shot", 0.2)]
    [InlineData("Celestial Shot", 0.5)]
    [InlineData("Multishot", 0.0)]
    [InlineData("Multishot", 0.2)]
    [InlineData("Multishot", 0.5)]
    [InlineData("Starfall Volley", 0.0)]
    [InlineData("Starfall Volley", 0.2)]
    [InlineData("Starfall Volley", 0.5)]
    public void An_Instant_Takes_The_Global_Cooldown_Of_1_5_Seconds_Over_1_Plus_Haste(string ability, double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), fight.Seconds());
    }

    [Theory]
    [InlineData("Lunarlight Mark")]
    [InlineData("Skystrider's Grace")]
    [InlineData("Skystrider's Supremacy")]
    public void Off_Global_Cooldown_Abilities_Take_No_Time(string ability)
    {
        var fight = StepFights.Elarion(haste: 0.2);

        fight.Cast(ability);

        AssertSeconds(0.0, fight.Seconds());
    }

    [Theory]
    [InlineData(false, 0.0)]
    [InlineData(false, 0.2)]
    [InlineData(false, 0.5)]
    [InlineData(true, 0.0)]
    [InlineData(true, 0.2)]
    [InlineData(true, 0.5)]
    public void Heartseeker_Barrage_Channels_For_2_Seconds_Or_2_5_With_Fusillade_Whatever_Your_Haste(bool fusillade, double haste)
    {
        var fight = StepFights.Elarion(haste: haste, talents: fusillade ? [Fusillade.TalentId] : []);

        fight.Cast<HeartseekerBarrage>();

        AssertSeconds(fusillade ? 2.5 : 2.0, fight.Seconds());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Event_Horizon_Takes_0_7_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();

        AssertSeconds(0.7 / (1 + haste), fight.Seconds());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Resurgent_Winds_Makes_The_Next_Highwind_Arrow_Instant(double haste)
    {
        var fight = StepFights.Elarion(haste: haste, talents: [ResurgentWinds.TalentId]);
        fight.ForceProcs(key => key == ResurgentWinds.ProcKey ? false : null);
        fight.Apply(ResurgentWinds.Buff);

        fight.Cast<HighwindArrow>();
        var instantArrowEnd = fight.Seconds();
        fight.Cast<HighwindArrow>();
        var castArrowEnd = fight.Seconds();

        using var check = new Checks(fight);
        check.Seconds(1.5 / (1 + haste), instantArrowEnd);
        check.Seconds(2.0 / (1 + haste), castArrowEnd - instantArrowEnd);
    }
}
