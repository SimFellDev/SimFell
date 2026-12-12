using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Mara.Talents;

namespace FellowshipSim.Tests.Functional;

public class MaraCooldowns
{
    [Theory]
    [InlineData("Maiden of Death", 60, 0.0)]
    [InlineData("Maiden of Death", 60, 0.5)]
    [InlineData("Final Stratagem", 180, 0.0)]
    [InlineData("Final Stratagem", 180, 0.5)]
    public void Fixed_Cooldowns_Ignore_Haste(string ability, double cooldown, double haste)
    {
        var fight = StepFights.Mara(haste: haste);

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Fact]
    public void Hemorrhaging_Strike_Has_No_Cooldown()
    {
        var fight = StepFights.Mara();
        fight.Set(Mara.ComboPoints, 1);

        fight.Cast<HemorrhagingStrike>();
        fight.Set(Mara.ComboPoints, 1);

        Assert.True(fight.IsReady<HemorrhagingStrike>());
        fight.Cast<HemorrhagingStrike>();
        var casts = fight.CastsCompleted("Hemorrhaging Strike");
        AssertSeconds(1.0, (casts[1].Time - casts[0].Time).TotalSeconds);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Widows_Bite_Has_3_Charges_Recharging_With_Haste(double haste)
    {
        var fight = StepFights.Mara(haste: haste);
        Assert.Equal(3, fight.Charges<WidowsBite>());

        fight.Cast<WidowsBite>();
        var end = fight.CompletedAt("Widow's Bite") + 9 / (1 + haste);

        Assert.Equal(1 + haste, fight.AccelerationRate<WidowsBite>());
        fight.WaitUntil(end - 0.1);
        Assert.Equal(2, fight.Charges<WidowsBite>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(3, fight.Charges<WidowsBite>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Brooding_Shadows_Spends_A_Charge_When_An_Attack_Ends_Stealth_Recharging_With_Haste(double haste)
    {
        var fight = StepFights.Mara(haste: haste);

        fight.Cast<BroodingShadows>();
        Assert.Equal(2, fight.Charges<BroodingShadows>());

        fight.Cast<StealthBackstab>();
        var end = fight.CompletedAt("Stealth Backstab") + 15 / (1 + haste);

        Assert.Equal(1 + haste, fight.AccelerationRate<BroodingShadows>());
        fight.WaitUntil(end - 0.1);
        Assert.Equal(1, fight.Charges<BroodingShadows>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(2, fight.Charges<BroodingShadows>());
    }

    [Fact]
    public void A_Recast_Of_Brooding_Shadows_Ends_Stealth_And_Spends_No_Charge()
    {
        var fight = StepFights.Mara();

        fight.Cast<BroodingShadows>();
        Assert.True(fight.Has(BroodingShadows.Stealth));
        fight.Wait(1);

        fight.Cast<BroodingShadows>();

        using var check = new Checks(fight);
        check.False(fight.Has(BroodingShadows.Stealth));
        check.Equal(2, fight.Charges<BroodingShadows>());
    }

    [Fact]
    public void Macabre_Stratagem_Has_A_180_Second_Cooldown()
    {
        var fight = StepFights.Mara(talents: [MacabreStratagemTalent.TalentId]);

        fight.Cast<MacabreStratagem>();
        var end = fight.CompletedAt("Macabre Stratagem") + 180;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<MacabreStratagem>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<MacabreStratagem>());
    }

    [Fact]
    public void Sinners_Pride_Reduces_Maiden_Of_Deaths_Cooldown_By_0_6_Seconds_Per_Combo_Point()
    {
        var fight = StepFights.Mara(talents: [SinnersPride.TalentId]);

        fight.Cast<MaidenOfDeath>();
        var end = fight.CompletedAt("Maiden of Death") + 60 - 6 * 0.6;
        fight.Set(Mara.ComboPoints, 6);
        fight.Cast<QueensFang>();

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<MaidenOfDeath>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<MaidenOfDeath>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void The_Auto_Attack_Swings_Every_1_5_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Mara(haste: haste);

        fight.Cast<Attack>();
        var end = fight.CompletedAt("Attack") + 1.5 / (1 + haste);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<Attack>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<Attack>());
    }
}
