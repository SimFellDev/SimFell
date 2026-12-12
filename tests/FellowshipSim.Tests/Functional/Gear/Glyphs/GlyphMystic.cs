using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class GlyphMystic
{
    private static double FirstHit(string hero, string ability, int rank, double spirit)
    {
        var fight = StepFights.Of(hero, spirit: spirit, glyphs: StepFights.Ranked(TheMystic.GlyphId, rank)).WithoutDamageSpread();
        fight.FillResources();

        if (ability == "Detonate") fight.Cast("Searing Blaze");
        fight.Cast(ability);
        fight.Wait(3);

        return fight.Damage(ability)[0].Value;
    }

    [Theory]
    [InlineData("Rime", "Ice Comet", 1, 0.003, 0.3)]
    [InlineData("Rime", "Ice Comet", 2, 0.005, 0.3)]
    [InlineData("Rime", "Ice Comet", 3, 0.008, 0.3)]
    [InlineData("Rime", "Ice Comet", 4, 0.012, 0.09)]
    [InlineData("Rime", "Ice Comet", 4, 0.012, 0.3)]
    [InlineData("Rime", "Ice Comet", 4, 0.012, 0.5)]
    [InlineData("Rime", "Ice Comet", 4, 0.012, 0.8)]
    [InlineData("Ardeos", "Detonate", 4, 0.012, 0.3, Skip = "Per the user: whether The Mystic reaches Detonate's effects is not known")]
    [InlineData("Elarion", "Highwind Arrow", 4, 0.012, 0.3)]
    [InlineData("Gunde", "Rupture", 4, 0.012, 0.3)]
    [InlineData("Mara", "Queen's Fang", 4, 0.012, 0.3)]
    [InlineData("Tariq", "Skull Crusher", 4, 0.012, 0.3)]
    public void The_Mystic_Raises_Power_Abilities_For_Every_Step_Of_Spirit(string hero, string power, int rank, double powerPerStep,
        double spirit)
    {
        var plainHit = FirstHit(hero, power, rank: 0, spirit);
        var mysticHit = FirstHit(hero, power, rank, spirit);

        AssertRatio(1 + powerPerStep * Math.Min(spirit, 0.5) * 100 / 3, mysticHit / plainHit);
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Bursting Ice")]
    public void The_Mystic_Leaves_Other_Abilities_Alone(string ability)
    {
        var plainHit = FirstHit("Rime", ability, rank: 0, spirit: 0.3);
        var mysticHit = FirstHit("Rime", ability, rank: 4, spirit: 0.3);

        AssertRatio(1.0, mysticHit / plainHit);
    }
}
