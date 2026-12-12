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
        var fight = StepFights.Of(hero, augmentations: [new(SeizedOpportunity.SigilId, rank)]);

        using var check = new Checks(fight);
        for (var cast = 0; cast < 50 && fight.Crits().Count < 20; cast++)
        {
            check.Equal(0, fight.CritChance(), what: $"crit chance after {fight.Crits().Count} crits");
            fight.FillResources();
            fight.CastWhenReady(ability, crit: true);
            fight.Wait(1);
        }
        check.Equal(20, fight.Crits().Count, what: "crits, the 20th the last");
        check.Equal(critChance, fight.CritChance());
    }

    [Fact]
    public void Seized_Opportunity_Lasts_12_Seconds()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(SeizedOpportunity.SigilId, 1)]);

        for (var cast = 0; cast < 20; cast++) fight.Cast("Frost Bolt", crit: true);
        fight.Wait(1);
        var start = fight.Damage("Frost Bolt")[19].Time.TotalSeconds;

        fight.WaitUntil(start + 12 - 0.1);
        Assert.Equal(0.0336, fight.CritChance(), 1e-9);
        fight.WaitUntil(start + 12 + 0.1);
        Assert.Equal(0, fight.CritChance(), 1e-9);
    }

    [Fact]
    public void Only_Critical_Strikes_Outside_Seized_Opportunity_Count()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(SeizedOpportunity.SigilId, 1)]);

        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt", crit: false);
        fight.Wait(1);

        using var check = new Checks(fight);
        check.Equal(0, fight.Stacks(SeizedOpportunity.Counter));
        for (var cast = 0; cast < 20; cast++) fight.Cast("Frost Bolt", crit: true);
        fight.Wait(1);
        for (var cast = 0; cast < 3; cast++) fight.Cast("Frost Bolt", crit: true);
        fight.Wait(1);
        check.Equal(0, fight.Stacks(SeizedOpportunity.Counter));
    }
}
