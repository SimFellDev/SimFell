using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeHasteBreakpoints
{
    [Theory]
    [InlineData(0.00)]
    [InlineData(0.05)]
    [InlineData(0.10)]
    [InlineData(0.15)]
    [InlineData(0.20)]
    [InlineData(0.25)]
    [InlineData(0.30)]
    [InlineData(0.35)]
    [InlineData(0.40)]
    [InlineData(0.45)]
    [InlineData(0.50)]
    public void Bursting_Ice_Hits_Once_Per_Full_Tick_Plus_A_Partial_Over_0_1_Seconds(double haste)
    {
        double tick = 0.5 / (1 + haste);
        int hits = FullTicks(3.0, tick) + PartialTick(3.0, tick, 0.1);
        var f = StepFights.Rime(haste: haste);

        f.Cast<BurstingIce>();
        f.Wait(4.0);

        Assert.Equal(hits, f.Damage<BurstingIce>().Count);
    }

    [Theory]
    [InlineData(false, false, 0.00)]
    [InlineData(false, false, 0.05)]
    [InlineData(false, false, 0.10)]
    [InlineData(false, false, 0.15)]
    [InlineData(false, false, 0.20)]
    [InlineData(false, false, 0.25)]
    [InlineData(false, false, 0.30)]
    [InlineData(false, false, 0.35)]
    [InlineData(false, false, 0.40)]
    [InlineData(false, false, 0.45)]
    [InlineData(false, false, 0.50)]
    [InlineData(false, false, 0.75)]
    [InlineData(false, false, 1.00)]
    [InlineData(true, false, 0.00)]
    [InlineData(true, false, 0.05)]
    [InlineData(true, false, 0.10)]
    [InlineData(true, false, 0.15)]
    [InlineData(true, false, 0.20)]
    [InlineData(true, false, 0.25)]
    [InlineData(true, false, 0.30)]
    [InlineData(true, false, 0.35)]
    [InlineData(true, false, 0.40)]
    [InlineData(true, false, 0.45)]
    [InlineData(true, false, 0.50)]
    [InlineData(true, false, 0.75)]
    [InlineData(true, false, 1.00)]
    [InlineData(false, true, 0.00)]
    [InlineData(false, true, 0.05)]
    [InlineData(false, true, 0.10)]
    [InlineData(false, true, 0.15)]
    [InlineData(false, true, 0.20)]
    [InlineData(false, true, 0.25)]
    [InlineData(false, true, 0.30)]
    [InlineData(false, true, 0.35)]
    [InlineData(false, true, 0.40)]
    [InlineData(false, true, 0.45)]
    [InlineData(false, true, 0.50)]
    [InlineData(false, true, 0.75)]
    [InlineData(false, true, 1.00)]
    [InlineData(true, true, 0.00)]
    [InlineData(true, true, 0.05)]
    [InlineData(true, true, 0.10)]
    [InlineData(true, true, 0.15)]
    [InlineData(true, true, 0.20)]
    [InlineData(true, true, 0.25)]
    [InlineData(true, true, 0.30)]
    [InlineData(true, true, 0.35)]
    [InlineData(true, true, 0.40)]
    [InlineData(true, true, 0.45)]
    [InlineData(true, true, 0.50)]
    [InlineData(true, true, 0.75)]
    [InlineData(true, true, 1.00)]
    public void Freezing_Torrent_Hits_On_Cast_Once_Per_Full_Tick_Plus_A_Partial_For_Any_Time_Left(bool supreme, bool soulfrost,
        double haste)
    {
        double channel = supreme ? 2.8 : 2.0;
        double tick = 0.4 / (soulfrost ? 1.4 : 1.0) / (1 + haste);
        int hits = 1 + FullTicks(channel, tick) + PartialTick(channel, tick, 1e-6);
        var talents = new List<int>();
        if (supreme) talents.Add(SupremeTorrent.TalentId);
        if (soulfrost) talents.Add(SoulfrostTorrent.TalentId);
        var f = StepFights.Rime(haste: haste, talents: [.. talents]);
        if (soulfrost) f.Apply(SoulfrostTorrent.Buff);

        f.Cast<FreezingTorrent>();
        f.Wait(1.0);

        Assert.Equal(hits, f.Damage<FreezingTorrent>().Count);
    }
}
