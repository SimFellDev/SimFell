using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ArdeosHasteBreakpoints
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Searing_Blaze_Ticks_Every_2_Hasted_Seconds_For_30_Seconds(double haste)
    {
        var tick = 2.0 / (1 + haste);
        var ticks = FullTicks(30.0, tick) + PartialTick(30.0, tick, 0.1);
        var fight = StepFights.Ardeos(haste: haste);

        fight.Cast<SearingBlaze>();
        fight.Wait(60);

        Assert.Equal(ticks, fight.Ticks(SearingBlazeDot.EffectId).Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    public void Engulfing_Flames_Ticks_Every_1_5_Hasted_Seconds_For_9_Seconds(double haste)
    {
        var tick = 1.5 / (1 + haste);
        var ticks = FullTicks(9.0, tick) + PartialTick(9.0, tick, 0.1);
        var fight = StepFights.Ardeos(haste: haste);

        fight.Cast<EngulfingFlames>();
        fight.Wait(60);

        Assert.Equal(ticks, fight.Ticks(EngulfingFlamesDot.EffectId).Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.16)]
    [InlineData(0.165)]
    [InlineData(0.2)]
    [InlineData(0.36)]
    [InlineData(0.365)]
    [InlineData(0.375)]
    public void Incinerates_Burn_Ticks_Every_3_Seconds_Hasted_By_Spirit_Of_Heroism(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<Incinerate>();
        fight.Wait(60);
        var channelHits = fight.DirectHits<Incinerate>();

        var tick = 3.0 / (1 + haste + 0.3);
        var duration = 12.0 + (channelHits[^1].Time - channelHits[0].Time).TotalSeconds;
        var ticks = FullTicks(duration, tick) + PartialTick(duration, tick, 0.1);

        Assert.Equal(ticks, fight.Ticks(IncinerateDot.EffectId).Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(0.1)]
    [InlineData(0.105)]
    [InlineData(0.15)]
    [InlineData(0.2)]
    [InlineData(0.25)]
    [InlineData(0.3)]
    [InlineData(0.302)]
    [InlineData(0.315)]
    [InlineData(0.4)]
    [InlineData(0.5)]
    public void Incinerate_Hits_On_Start_Then_Every_Hasted_Half_Second_Plus_A_Partial_Of_At_Least_A_Server_Frame(double haste)
    {
        var channelHaste = haste + 0.3;
        var tick = 0.5 / (1 + channelHaste);
        var hits = 1 + FullTicks(2.5, tick) + PartialTick(2.5, tick, PeriodicEffect.ServerFrameSeconds);
        var fight = StepFights.Ardeos(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<Incinerate>();

        Assert.Equal(hits, fight.DirectHits<Incinerate>().Count);
    }
}
