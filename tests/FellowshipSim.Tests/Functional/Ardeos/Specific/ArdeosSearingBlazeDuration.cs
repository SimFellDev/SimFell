using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosSearingBlazeDuration
{
    [Theory]
    [InlineData(20.0)]
    [InlineData(10.0)]
    [InlineData(9.0)]
    [InlineData(5.0)]
    [InlineData(1.0)]
    public void Recasting_Searing_Blaze_Adds_30_Seconds_To_Its_Time_Left_Up_To_39(double leftAtRecast)
    {
        var f = StepFights.Ardeos();

        f.Cast<SearingBlaze>();
        f.WaitUntil(f.CompletedAt("Searing Blaze") + 30.0 - leftAtRecast);

        f.Cast<SearingBlaze>();
        double end = f.CompletedAt("Searing Blaze") + Math.Min(39.0, 30.0 + leftAtRecast);

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Searing Blaze"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Searing Blaze"));
    }

    [Theory]
    [InlineData(6.0)]
    [InlineData(10.0)]
    public void Incinerate_After_A_Recast_Brings_Searing_Blaze_Up_To_Its_Refreshed_Duration(double leftAtRecast)
    {
        var f = StepFights.Ardeos();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<SearingBlaze>();
        f.WaitUntil(f.CompletedAt("Searing Blaze") + 30.0 - leftAtRecast);
        f.Cast<SearingBlaze>();
        double maximum = Math.Min(39.0, 30.0 + leftAtRecast);

        f.Cast<Incinerate>();
        double end = f.DirectHits<Incinerate>().Last().Time.TotalSeconds + maximum;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Searing Blaze"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Searing Blaze"));
    }

    [Theory]
    [InlineData(6.0)]
    [InlineData(10.0)]
    public void Backdraft_After_A_Recast_Brings_Searing_Blaze_Up_To_Its_Refreshed_Duration(double leftAtRecast)
    {
        var f = StepFights.Ardeos(talents: [Backdraft.TalentId]);

        f.Cast<SearingBlaze>();
        f.WaitUntil(f.CompletedAt("Searing Blaze") + 30.0 - leftAtRecast);
        f.Cast<SearingBlaze>();
        double maximum = Math.Min(39.0, 30.0 + leftAtRecast);

        for (int i = 0; i < 3; i++)
        {
            f.Set(Ardeos.Cinders, 100);
            f.Cast<Detonate>();
        }
        double end = f.CompletedAt("Detonate") + maximum;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Searing Blaze"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Searing Blaze"));
    }
}
