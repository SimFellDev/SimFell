using FellowshipSim.Core.Customization.Sigils;

namespace FellowshipSim.Tests.Functional;

public class SigilSeizedOpportunity
{
    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.0336)]
    [InlineData("Rime", "Frost Bolt", 2, 0.0624)]
    [InlineData("Rime", "Frost Bolt", 3, 0.0912)]
    [InlineData("Rime", "Frost Bolt", 4, 0.1196)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.1196)]
    [InlineData("Elarion", "Focused Shot", 4, 0.1196)]
    [InlineData("Gunde", "Double Strike", 4, 0.1196)]
    [InlineData("Mara", "Skittering Blades", 4, 0.1196)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.1196)]
    public void Seized_Opportunity_Gives_Crit_Rating_On_The_20th_Critical_Strike(string hero, string ability, int rank, double critChance)
    {
        var f = StepFights.Of(hero, augmentations: [new(SeizedOpportunity.SigilId, rank)]);

        using var check = new Checks(f);
        for (int cast = 0; cast < 50 && f.Crits().Count < 20; cast++)
        {
            check.Equal(0, f.CritChance(), what: $"crit chance after {f.Crits().Count} crits");
            f.FillResources();
            f.CastWhenReady(ability, crit: true);
            f.Wait(1);
        }
        check.Equal(20, f.Crits().Count, what: "crits, the 20th the last");
        check.Equal(critChance, f.CritChance());
    }

    [Fact]
    public void Seized_Opportunity_Lasts_12_Seconds()
    {
        var f = StepFights.Of("Rime", augmentations: [new(SeizedOpportunity.SigilId, 1)]);

        for (int cast = 0; cast < 20; cast++) f.Cast("Frost Bolt", crit: true);
        f.Wait(1);
        double start = f.Damage("Frost Bolt")[19].Time.TotalSeconds;

        f.WaitUntil(start + 12 - 0.1);
        Assert.Equal(0.0336, f.CritChance(), 1e-9);
        f.WaitUntil(start + 12 + 0.1);
        Assert.Equal(0, f.CritChance(), 1e-9);
    }

    [Fact]
    public void Only_Critical_Strikes_Outside_Seized_Opportunity_Count()
    {
        var f = StepFights.Of("Rime", augmentations: [new(SeizedOpportunity.SigilId, 1)]);

        for (int cast = 0; cast < 3; cast++) f.Cast("Frost Bolt", crit: false);
        f.Wait(1);

        using var check = new Checks(f);
        check.Equal(0, f.Stacks(SeizedOpportunity.Counter));
        for (int cast = 0; cast < 20; cast++) f.Cast("Frost Bolt", crit: true);
        f.Wait(1);
        for (int cast = 0; cast < 3; cast++) f.Cast("Frost Bolt", crit: true);
        f.Wait(1);
        check.Equal(0, f.Stacks(SeizedOpportunity.Counter));
    }
}
