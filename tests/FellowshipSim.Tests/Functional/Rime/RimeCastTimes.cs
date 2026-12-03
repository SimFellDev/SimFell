using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeCastTimes
{
    [Theory]
    [InlineData("Frost Bolt", 1.5, 0.0)]
    [InlineData("Frost Bolt", 1.5, 0.2)]
    [InlineData("Frost Bolt", 1.5, 0.4)]
    [InlineData("Bursting Ice", 2.0, 0.0)]
    [InlineData("Bursting Ice", 2.0, 0.2)]
    [InlineData("Bursting Ice", 2.0, 0.4)]
    [InlineData("Glacial Blast", 1.5, 0.0)]
    [InlineData("Glacial Blast", 1.5, 0.2)]
    [InlineData("Glacial Blast", 1.5, 0.4)]
    [InlineData("Wrath of Winter", 1.5, 0.0)]
    [InlineData("Wrath of Winter", 1.5, 0.2)]
    [InlineData("Wrath of Winter", 1.5, 0.4)]
    public void A_Cast_Takes_Its_Cast_Time_Over_1_Plus_Haste(string ability, double castTime, double haste)
    {
        var f = StepFights.Rime(haste: haste);
        f.FillResources();

        f.Cast(ability);

        AssertSeconds(castTime / (1 + haste), f.Seconds());
    }

    [Theory]
    [InlineData("Cold Snap", 0.0)]
    [InlineData("Cold Snap", 0.2)]
    [InlineData("Cold Snap", 0.4)]
    [InlineData("Ice Comet", 0.0)]
    [InlineData("Ice Comet", 0.2)]
    [InlineData("Ice Comet", 0.4)]
    public void An_Instant_Takes_The_Global_Cooldown_Of_1_5_Seconds_Over_1_Plus_Haste(string ability, double haste)
    {
        var f = StepFights.Rime(haste: haste);
        f.FillResources();

        f.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), f.Seconds());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Greater_Glacial_Blast_Makes_Glacial_Blast_A_2_Second_Cast_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Rime(haste: haste, talents: [GreaterGlacialBlast.TalentId]);
        f.RimeOf().WinterOrbs = 2;

        f.Cast<GlacialBlast>();

        AssertSeconds(2.0 / (1 + haste), f.Seconds());
    }

    [Theory]
    [InlineData(false, 2.0, 0.0)]
    [InlineData(false, 2.0, 0.2)]
    [InlineData(false, 2.0, 0.4)]
    [InlineData(true, 2.8, 0.0)]
    [InlineData(true, 2.8, 0.2)]
    [InlineData(true, 2.8, 0.4)]
    public void Haste_Does_Not_Shorten_Freezing_Torrent(bool supreme, double channel, double haste)
    {
        var f = StepFights.Rime(haste: haste, talents: supreme ? [SupremeTorrent.TalentId] : []);

        f.Cast<FreezingTorrent>();

        AssertSeconds(channel, f.Seconds());
    }
}
