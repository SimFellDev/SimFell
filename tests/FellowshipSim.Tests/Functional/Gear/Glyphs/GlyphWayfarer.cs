using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GlyphWayfarer
{
    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.06)]
    [InlineData("Rime", "Frost Bolt", 2, 0.10)]
    [InlineData("Rime", "Frost Bolt", 3, 0.16)]
    [InlineData("Rime", "Frost Bolt", 4, 0.25)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.25)]
    [InlineData("Elarion", "Focused Shot", 4, 0.25)]
    [InlineData("Gunde", "Double Strike", 4, 0.25)]
    [InlineData("Mara", "Skittering Blades", 4, 0.25)]
    [InlineData("Tariq", "Wild Swing", 4, 0.25)]
    public void The_Wayfarer_Gives_Haste_From_Your_First_Ability(string hero, string basic, int rank, double haste)
    {
        var fight = StepFights.Of(hero, glyphs: [new(TheWayfarer.GlyphId, rank)]);

        fight.Cast(basic);

        using var check = new Checks(fight);
        check.True(fight.Has(TheWayfarer.Buff));
        check.Equal(haste, fight.Haste());
    }

    [Fact]
    public void The_Wayfarer_Lasts_14_Seconds()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheWayfarer.GlyphId, 4)]);

        fight.Cast("Frost Bolt");

        fight.WaitUntil(14 - 0.1);
        Assert.True(fight.Has(TheWayfarer.Buff));
        fight.WaitUntil(14 + 0.1);
        Assert.False(fight.Has(TheWayfarer.Buff));
    }

    [Fact]
    public void The_Wayfarer_Comes_Again_Every_60_Seconds()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheWayfarer.GlyphId, 4)]);

        fight.Cast("Frost Bolt");

        fight.WaitUntil(60 - 0.1);
        Assert.False(fight.Has(TheWayfarer.Buff));
        fight.WaitUntil(60 + 0.1);
        Assert.True(fight.Has(TheWayfarer.Buff));
    }

    [Theory]
    [InlineData("Rime", "Bursting Ice", 10.0)]
    [InlineData("Ardeos", "Fire Ball", 30.0)]
    [InlineData("Elarion", "Multishot", 0.0)]
    [InlineData("Gunde", "Blood Arc", 9.0)]
    [InlineData("Mara", "Widow's Bite", 9.0)]
    [InlineData("Tariq", "Heavy Strike", 8.0)]
    public void A_Core_Ability_Brings_The_Next_Wayfarer_Closer(string hero, string core, double cooldown)
    {
        var fight = StepFights.Of(hero, glyphs: [new(TheWayfarer.GlyphId, 1)]);
        fight.FillResources();

        fight.Cast(core);
        var next = 60 - Math.Clamp(cooldown * 4 / 30, 0.2, 8);

        fight.WaitUntil(next - 0.1);
        Assert.False(fight.Has(TheWayfarer.Buff));
        fight.WaitUntil(next + 0.1);
        Assert.True(fight.Has(TheWayfarer.Buff));
    }

    [Theory]
    [InlineData("Ice Comet")]
    [InlineData("Ice Blitz")]
    [InlineData("Frigid Winds")]
    public void Only_Core_Abilities_Bring_The_Next_Wayfarer_Closer(string ability)
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheWayfarer.GlyphId, 1)]);
        fight.FillResources();

        fight.Cast(ability);

        fight.WaitUntil(60 - 0.1);
        Assert.False(fight.Has(TheWayfarer.Buff));
        fight.WaitUntil(60 + 0.1);
        Assert.True(fight.Has(TheWayfarer.Buff));
    }

    [Fact]
    public void Each_Core_Cast_Brings_The_Next_Wayfarer_Closer()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheWayfarer.GlyphId, 1)]);

        fight.Cast("Bursting Ice");
        fight.ResetCooldown<BurstingIce>();
        fight.Cast("Bursting Ice");
        var next = 60 - 2 * 10.0 * 4 / 30;

        fight.WaitUntil(next - 0.1);
        Assert.False(fight.Has(TheWayfarer.Buff));
        fight.WaitUntil(next + 0.1);
        Assert.True(fight.Has(TheWayfarer.Buff));
    }
}
