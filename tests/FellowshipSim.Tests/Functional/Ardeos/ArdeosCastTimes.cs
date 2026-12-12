using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ArdeosCastTimes
{
    [Theory]
    [InlineData("Searing Blaze", 0.0)]
    [InlineData("Searing Blaze", 0.2)]
    [InlineData("Fire Ball", 0.0)]
    [InlineData("Fire Ball", 0.2)]
    [InlineData("Fire Frogs", 0.0)]
    [InlineData("Fire Frogs", 0.2)]
    public void An_Instant_Takes_The_Global_Cooldown_Of_1_5_Seconds_Over_1_Plus_Haste(string ability, double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);

        fight.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), fight.Seconds());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Engulfing_Flames_Takes_1_5_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);

        fight.Cast<EngulfingFlames>();

        AssertSeconds(1.5 / (1 + haste), fight.Seconds());
    }

    [Theory]
    [InlineData(0.0, false, 31.0 / 30.0)]
    [InlineData(0.1, false, 31.0 / 30.0)]
    [InlineData(0.2, false, 31.0 / 30.0)]
    [InlineData(0.0, true, 29.0 / 30.0)]
    [InlineData(0.1, true, 29.0 / 30.0)]
    [InlineData(0.2, true, 29.0 / 30.0)]
    public void Detonate_Takes_A_Fixed_Time_Whatever_Your_Haste(double haste, bool legendary, double busy)
    {
        var fight = StepFights.Ardeos(haste: haste, legendaries: legendary ? [Explosivo.ChestItemId] : null);

        fight.Cast<SearingBlaze>();
        fight.Set(Ardeos.Cinders, 100);
        var start = fight.Seconds();

        fight.Cast<Detonate>();

        AssertSeconds(start + busy, fight.Seconds());
    }

    [Theory]
    [InlineData(false, 31.0 / 30.0)]
    [InlineData(true, 29.0 / 30.0)]
    public void Detonate_Cast_Again_At_Once_Repeats_At_Its_Global_Cooldown(bool legendary, double interval)
    {
        var fight = StepFights.Ardeos(legendaries: legendary ? [Explosivo.ChestItemId] : null);

        fight.Cast<SearingBlaze>();
        for (var step = 0; step < 10_000 && fight.CastsStarted("Detonate").Count < 6; step++)
        {
            fight.Set(Ardeos.Cinders, 100);
            if (!fight.TryCast<Detonate>().Succeeded) fight.Wait(0.001);
        }
        var starts = fight.CastsStarted("Detonate").Select(cast => cast.Time.TotalSeconds).ToList();

        using var check = new Checks(fight);
        for (var i = 1; i < starts.Count; i++)
            check.Seconds(interval, starts[i] - starts[i - 1], what: $"time between casts {i} and {i + 1}");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Incinerate_Takes_A_1_5_Second_Cast_Over_1_Plus_Haste_Then_A_2_5_Second_Channel(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<Incinerate>();

        using var check = new Checks(fight);
        check.Seconds(1.5 / (1 + haste), fight.CompletedAt("Incinerate"));
        check.Seconds(1.5 / (1 + haste) + 2.5, fight.Seconds());
    }
}
