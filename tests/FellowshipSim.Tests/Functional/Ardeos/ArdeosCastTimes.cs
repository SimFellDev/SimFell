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
        var f = StepFights.Ardeos(haste: haste);

        f.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), f.Seconds());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Engulfing_Flames_Takes_1_5_Seconds_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);

        f.Cast<EngulfingFlames>();

        AssertSeconds(1.5 / (1 + haste), f.Seconds());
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
        var f = StepFights.Ardeos(haste: haste, legendaries: legendary ? [Explosivo.ChestItemId] : null);

        f.Cast<SearingBlaze>();
        f.Set(Ardeos.Cinders, 100);
        double start = f.Seconds();

        f.Cast<Detonate>();

        AssertSeconds(start + busy, f.Seconds());
    }

    [Theory]
    [InlineData(false, 31.0 / 30.0)]
    [InlineData(true, 29.0 / 30.0)]
    public void Detonate_Cast_Again_At_Once_Repeats_At_Its_Global_Cooldown(bool legendary, double interval)
    {
        var f = StepFights.Ardeos(legendaries: legendary ? [Explosivo.ChestItemId] : null);

        f.Cast<SearingBlaze>();
        for (int step = 0; step < 10_000 && f.CastsStarted("Detonate").Count < 6; step++)
        {
            f.Set(Ardeos.Cinders, 100);
            if (!f.TryCast<Detonate>().Succeeded) f.Wait(0.001);
        }
        var starts = f.CastsStarted("Detonate").Select(cast => cast.Time.TotalSeconds).ToList();

        using var check = new Checks(f);
        for (int i = 1; i < starts.Count; i++)
            check.Seconds(interval, starts[i] - starts[i - 1], what: $"time between casts {i} and {i + 1}");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Incinerate_Takes_A_1_5_Second_Cast_Over_1_Plus_Haste_Then_A_2_5_Second_Channel(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<Incinerate>();

        using var check = new Checks(f);
        check.Seconds(1.5 / (1 + haste), f.CompletedAt("Incinerate"));
        check.Seconds(1.5 / (1 + haste) + 2.5, f.Seconds());
    }
}
