using FellowshipSim.Core.Customization.Glyphs;

namespace FellowshipSim.Tests.Functional;

public class GlyphTrickster
{
    [Theory]
    [InlineData("Rime", "Ice Comet", 1, 0.025)]
    [InlineData("Rime", "Ice Comet", 2, 0.04)]
    [InlineData("Rime", "Ice Comet", 3, 0.064)]
    [InlineData("Rime", "Ice Comet", 4, 0.10)]
    [InlineData("Ardeos", "Detonate", 4, 0.10)]
    [InlineData("Elarion", "Highwind Arrow", 4, 0.10)]
    [InlineData("Gunde", "Rupture", 4, 0.10)]
    [InlineData("Mara", "Queen's Fang", 4, 0.10)]
    [InlineData("Tariq", "Skull Crusher", 4, 0.10)]
    public void The_Trickster_Power_Abilities_Give_Crit_Chance(string hero, string power, int rank, double critChance)
    {
        var fight = StepFights.Of(hero, glyphs: [new(TheTrickster.GlyphId, rank)]);
        fight.FillResources();

        fight.Cast(power);

        Assert.Equal(critChance, fight.CritChance(), 1e-9);
    }

    [Fact]
    public void The_Tricksters_Crit_Chance_Lasts_4_Seconds()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheTrickster.GlyphId, 4)]);
        fight.FillResources();

        fight.Cast("Glacial Blast");
        var start = fight.CastsStarted("Glacial Blast").Last().Time.TotalSeconds;

        using var check = new Checks(fight);
        fight.WaitUntil(start + 4 - 0.1);
        check.Equal(0.10, fight.CritChance());
        fight.WaitUntil(start + 4 + 0.1);
        check.Equal(0, fight.CritChance());
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Bursting Ice")]
    [InlineData("Ice Blitz")]
    [InlineData("Wrath of Winter")]
    [InlineData("Frigid Winds")]
    public void Only_Power_Abilities_Give_The_Tricksters_Crit_Chance(string ability)
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheTrickster.GlyphId, 4)]);
        fight.FillResources();

        fight.Cast(ability);

        Assert.Equal(0, fight.CritChance());
    }

    [Fact]
    public void A_Second_Power_Ability_Refreshes_The_Trickster()
    {
        var fight = StepFights.Of("Rime", glyphs: [new(TheTrickster.GlyphId, 4)]);
        fight.FillResources();

        fight.Cast("Ice Comet");
        fight.Cast("Glacial Blast");
        var start = fight.CastsStarted("Glacial Blast").Last().Time.TotalSeconds;

        using var check = new Checks(fight);
        check.Equal(0.10, fight.CritChance());
        fight.WaitUntil(start + 4 - 0.1);
        check.Equal(0.10, fight.CritChance());
        fight.WaitUntil(start + 4 + 0.1);
        check.Equal(0, fight.CritChance());
    }
}
