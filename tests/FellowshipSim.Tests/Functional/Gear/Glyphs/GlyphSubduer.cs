using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class GlyphSubduer
{
    private static double FirstHit(string hero, string ability, string hit, int rank, double health)
    {
        var fight = StepFights.Of(hero, glyphs: StepFights.Ranked(TheSubduer.GlyphId, rank)).WithoutDamageSpread();
        fight.FillResources();
        fight.SetHealth(health);

        fight.Cast(ability);
        fight.Wait(8);

        return fight.Damage(hit)[0].Value;
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.05)]
    [InlineData("Rime", "Frost Bolt", 2, 0.10)]
    [InlineData("Rime", "Frost Bolt", 3, 0.15)]
    [InlineData("Rime", "Frost Bolt", 4, 0.20)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.20)]
    [InlineData("Elarion", "Focused Shot", 4, 0.20)]
    [InlineData("Gunde", "Double Strike", 4, 0.20)]
    [InlineData("Mara", "Skittering Blades", 4, 0.20)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.20)]
    public void The_Subduer_Deals_More_Damage_To_An_Enemy_At_30_Percent_Health(string hero, string ability, int rank, double bonus)
    {
        var plainHit = FirstHit(hero, ability, ability, rank: 0, health: 0.30);
        var subduerHit = FirstHit(hero, ability, ability, rank, health: 0.30);

        AssertRatio(1 + bonus, subduerHit / plainHit);
    }

    [Theory]
    [InlineData(0.26, 1.2)]
    [InlineData(0.34, 1.0)]
    public void The_Subduer_Counts_Enemies_At_30_Percent_Health_Or_Less(double health, double ratio)
    {
        double BoltHit(int rank)
        {
            var fight = StepFights.Of("Rime", glyphs: StepFights.Ranked(TheSubduer.GlyphId, rank)).WithoutDamageSpread();
            fight.SetHealth(health);

            fight.Cast("Frost Bolt");

            return fight.Damage("Frost Bolt")[0].Value;
        }

        var plainHit = BoltHit(rank: 0);
        var subduerHit = BoltHit(rank: 4);

        AssertRatio(ratio, subduerHit / plainHit);
    }

    [Theory]
    [InlineData("Rime", "Bursting Ice", "Bursting Ice")]
    [InlineData("Rime", "Ice Comet", "Ice Comet")]
    [InlineData("Ardeos", "Searing Blaze", "Searing Blaze")]
    [InlineData("Gunde", "Double Strike", "Rend", Skip = "Per the user: the sim may be wrong (Rend takes the Subduer twice, 1.44), not sure")]
    [InlineData("Gunde", "Butcher's Hook", "Butcher's Hook")]
    [InlineData("Mara", "Hemorrhaging Strike", "Hemorrhage")]
    public void The_Subduer_Raises_All_Your_Damage_To_A_Low_Health_Enemy(string hero, string ability, string hit)
    {
        var plainHit = FirstHit(hero, ability, hit, rank: 0, health: 0.30);
        var subduerHit = FirstHit(hero, ability, hit, rank: 4, health: 0.30);

        AssertRatio(1.2, subduerHit / plainHit);
    }
}
