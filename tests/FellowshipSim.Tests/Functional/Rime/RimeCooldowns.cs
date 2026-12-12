using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeCooldowns
{
    private static readonly string[] Majors = ["Ice Blitz", "Winter's Blessing", "Flight of the Navir"];

    [Theory]
    [InlineData("Bursting Ice", 10.0, 0.0)]
    [InlineData("Bursting Ice", 10.0, 0.4)]
    [InlineData("Freezing Torrent", 15.0, 0.0)]
    [InlineData("Freezing Torrent", 15.0, 0.4)]
    [InlineData("Ice Blitz", 60.0, 0.0)]
    [InlineData("Ice Blitz", 60.0, 0.4)]
    [InlineData("Winter's Blessing", 60.0, 0.0)]
    [InlineData("Winter's Blessing", 60.0, 0.4)]
    [InlineData("Flight of the Navir", 60.0, 0.0)]
    [InlineData("Flight of the Navir", 60.0, 0.4)]
    public void Cooldowns_Other_Than_Cold_Snap_Are_Not_Hasted(string ability, double cooldown, double haste)
    {
        var fight = StepFights.Rime(haste: haste);

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Cold_Snap_Has_A_Hasted_Cooldown(double haste)
    {
        var fight = StepFights.Rime(haste: haste);

        fight.Cast<ColdSnap>();
        var end = fight.CompletedAt("Cold Snap") + 12.0 / (1 + haste);

        Assert.Equal(1 + haste, fight.AccelerationRate<ColdSnap>());
        fight.WaitUntil(end - 0.1);
        Assert.Equal(1, fight.Charges<ColdSnap>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(2, fight.Charges<ColdSnap>());
    }

    [Fact]
    public void Cold_Snap_Charges_Come_Back_One_At_A_Time()
    {
        var fight = StepFights.Rime();

        fight.Cast<ColdSnap>();
        fight.Cast<ColdSnap>();

        using var check = new Checks(fight);
        fight.WaitUntil(11.9);
        check.Equal(0, fight.Charges<ColdSnap>());
        fight.WaitUntil(12.1);
        check.Equal(1, fight.Charges<ColdSnap>());
        fight.WaitUntil(23.9);
        check.Equal(1, fight.Charges<ColdSnap>());
        fight.WaitUntil(24.1);
        check.Equal(2, fight.Charges<ColdSnap>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    public void Blessing_Of_The_Commander_And_Haste_Combine_On_Cold_Snap(double haste)
    {
        var fight = StepFights.Rime(haste: haste, gemPower: new() { [GemColor.Emerald] = 1500 });

        fight.Cast<ColdSnap>();
        var end = fight.CompletedAt("Cold Snap") + 12.0 * (1 - 0.12) / (1 + haste);

        Assert.Equal(1 + haste, fight.AccelerationRate<ColdSnap>());
        fight.WaitUntil(end - 0.1);
        Assert.Equal(1, fight.Charges<ColdSnap>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(2, fight.Charges<ColdSnap>());
    }

    [Theory]
    [InlineData("Glacial Blast", 2, false)]
    [InlineData("Ice Comet", 2, false)]
    [InlineData("Talon Strike", 1, true)]
    [InlineData("Talon Strike", 3, true)]
    [InlineData("Talon Strike", 5, true)]
    [InlineData("Rising Talons", 1, true)]
    [InlineData("Rising Talons", 3, true)]
    [InlineData("Rising Talons", 5, true)]
    public void Wisdom_Of_The_North_Takes_0_3_Seconds_Off_Per_Orb_Spent(string spender, int orbs, bool icyTalons)
    {
        var fight = StepFights.Rime(talents: icyTalons ? [WisdomOfTheNorth.TalentId, IcyTalons.TalentId] : [WisdomOfTheNorth.TalentId]);

        foreach (var major in Majors) fight.Cast(major);
        fight.RimeOf().WinterOrbs = orbs;

        fight.Cast(spender);
        var end = 60.0 - 0.3 * orbs;

        using var check = new Checks(fight);
        fight.WaitUntil(end - 0.1);
        foreach (var major in Majors) check.False(fight.IsReady(major), $"{major} ready");
        fight.WaitUntil(end + 0.1);
        foreach (var major in Majors) check.True(fight.IsReady(major), $"{major} ready");
    }

    [Fact]
    public void Wisdom_Of_The_North_Takes_0_3_Seconds_Off_For_An_Orb_Lost_Over_The_Maximum()
    {
        var fight = StepFights.Rime(talents: [WisdomOfTheNorth.TalentId]);

        foreach (var major in Majors) fight.Cast(major);
        fight.RimeOf().WinterOrbs = 5;

        fight.Cast<ColdSnap>();
        var end = 60.0 - 0.3;

        using var check = new Checks(fight);
        fight.WaitUntil(end - 0.1);
        foreach (var major in Majors) check.False(fight.IsReady(major), $"{major} ready");
        fight.WaitUntil(end + 0.1);
        foreach (var major in Majors) check.True(fight.IsReady(major), $"{major} ready");
    }

    [Fact]
    public void Wisdom_Of_The_North_And_Harrowing_Ice_Reductions_On_Flight_Of_The_Navir_Add_Up()
    {
        var fight = StepFights.Rime(talents: [WisdomOfTheNorth.TalentId, HarrowingIce.TalentId]);

        fight.Cast<FlightOfTheNavir>();
        fight.Apply(HarrowingIce.Buff, stacks: 30);

        fight.Cast<BurstingIce>();
        fight.Wait(1.0);
        fight.RimeOf().WinterOrbs = 2;
        fight.Cast<GlacialBlast>();
        var end = fight.CompletedAt("Flight of the Navir") + 60.0 - 5.0 - 0.3 * 2;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<FlightOfTheNavir>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<FlightOfTheNavir>());
    }

    [Fact]
    public void A_Free_Glacial_Assault_Talon_Strike_Counts_As_5_Orbs_Spent_For_Wisdom_Of_The_North()
    {
        var fight = StepFights.Rime(talents: [WisdomOfTheNorth.TalentId, GlacialAssault.TalentId, IcyTalons.TalentId]);

        fight.Cast<IceBlitz>();
        fight.Apply(GlacialAssault.Buff, stacks: 4);

        fight.Cast<TalonStrike>();
        var end = fight.CompletedAt("Ice Blitz") + 60.0 - 0.3 * 5;

        using var check = new Checks(fight);
        check.Equal(0, fight.RimeOf().WinterOrbs);
        fight.WaitUntil(end - 0.1);
        check.False(fight.IsReady<IceBlitz>());
        fight.WaitUntil(end + 0.1);
        check.True(fight.IsReady<IceBlitz>());
    }

    [Fact]
    public void Orbs_Refunded_By_Spirit_Do_Not_Reduce_Cooldowns_Again()
    {
        var fight = StepFights.Rime(talents: [WisdomOfTheNorth.TalentId], spirit: 0.2);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);

        fight.Cast<IceBlitz>();
        fight.RimeOf().WinterOrbs = 3;

        fight.Cast<GlacialBlast>();
        fight.Wait(0.3);
        var end = fight.CompletedAt("Ice Blitz") + 60.0 - 0.3 * 2;

        using var check = new Checks(fight);
        check.Equal(3, fight.RimeOf().WinterOrbs);
        fight.WaitUntil(end - 0.1);
        check.False(fight.IsReady<IceBlitz>());
        fight.WaitUntil(end + 0.1);
        check.True(fight.IsReady<IceBlitz>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    public void Chilling_Finesse_Takes_0_2_Seconds_Off_Bursting_Ice_Per_Torrent_Tick(double haste)
    {
        var fight = StepFights.Rime(haste: haste, talents: [ChillingFinesse.TalentId]);

        fight.Cast<BurstingIce>();

        fight.Cast<FreezingTorrent>();
        var ticks = fight.Damage<FreezingTorrent>().Count;
        var end = fight.CompletedAt("Bursting Ice") + 10.0 - 0.2 * ticks;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<BurstingIce>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<BurstingIce>());
    }

    [Fact]
    public void Chilling_Finesse_Takes_1_5_Seconds_Off_Freezing_Torrent_When_Cold_Snap_Is_Cast()
    {
        var fight = StepFights.Rime(talents: [ChillingFinesse.TalentId]);

        fight.Cast<FreezingTorrent>();

        fight.Cast<ColdSnap>();
        var end = fight.CompletedAt("Freezing Torrent") + 15.0 - 1.5;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<FreezingTorrent>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<FreezingTorrent>());
    }
}
