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
        var f = StepFights.Mara(haste: haste);

        f.Cast(ability);
        double end = f.CompletedAt(ability) + cooldown;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }

    [Fact]
    public void Hemorrhaging_Strike_Has_No_Cooldown()
    {
        var f = StepFights.Mara();
        f.Set(Mara.ComboPoints, 1);

        f.Cast<HemorrhagingStrike>();
        f.Set(Mara.ComboPoints, 1);

        Assert.True(f.IsReady<HemorrhagingStrike>());
        f.Cast<HemorrhagingStrike>();
        var casts = f.CastsCompleted("Hemorrhaging Strike");
        AssertSeconds(1.0, (casts[1].Time - casts[0].Time).TotalSeconds);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Widows_Bite_Has_3_Charges_Recharging_With_Haste(double haste)
    {
        var f = StepFights.Mara(haste: haste);
        Assert.Equal(3, f.Charges<WidowsBite>());

        f.Cast<WidowsBite>();
        double end = f.CompletedAt("Widow's Bite") + 9 / (1 + haste);

        Assert.Equal(1 + haste, f.AccelerationRate<WidowsBite>());
        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Charges<WidowsBite>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(3, f.Charges<WidowsBite>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Brooding_Shadows_Spends_A_Charge_When_An_Attack_Ends_Stealth_Recharging_With_Haste(double haste)
    {
        var f = StepFights.Mara(haste: haste);

        f.Cast<BroodingShadows>();
        Assert.Equal(2, f.Charges<BroodingShadows>());

        f.Cast<StealthBackstab>();
        double end = f.CompletedAt("Stealth Backstab") + 15 / (1 + haste);

        Assert.Equal(1 + haste, f.AccelerationRate<BroodingShadows>());
        f.WaitUntil(end - 0.1);
        Assert.Equal(1, f.Charges<BroodingShadows>());
        f.WaitUntil(end + 0.1);
        Assert.Equal(2, f.Charges<BroodingShadows>());
    }

    [Fact]
    public void A_Recast_Of_Brooding_Shadows_Ends_Stealth_And_Spends_No_Charge()
    {
        var f = StepFights.Mara();

        f.Cast<BroodingShadows>();
        Assert.True(f.Has(BroodingShadows.Stealth));
        f.Wait(1);

        f.Cast<BroodingShadows>();

        using var check = new Checks(f);
        check.False(f.Has(BroodingShadows.Stealth));
        check.Equal(2, f.Charges<BroodingShadows>());
    }

    [Fact]
    public void Macabre_Stratagem_Has_A_180_Second_Cooldown()
    {
        var f = StepFights.Mara(talents: [MacabreStratagemTalent.TalentId]);

        f.Cast<MacabreStratagem>();
        double end = f.CompletedAt("Macabre Stratagem") + 180;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<MacabreStratagem>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<MacabreStratagem>());
    }

    [Fact]
    public void Sinners_Pride_Reduces_Maiden_Of_Deaths_Cooldown_By_0_6_Seconds_Per_Combo_Point()
    {
        var f = StepFights.Mara(talents: [SinnersPride.TalentId]);

        f.Cast<MaidenOfDeath>();
        double end = f.CompletedAt("Maiden of Death") + 60 - 6 * 0.6;
        f.Set(Mara.ComboPoints, 6);
        f.Cast<QueensFang>();

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<MaidenOfDeath>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<MaidenOfDeath>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void The_Auto_Attack_Swings_Every_1_5_Seconds_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Mara(haste: haste);

        f.Cast<Attack>();
        double end = f.CompletedAt("Attack") + 1.5 / (1 + haste);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<Attack>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<Attack>());
    }
}
