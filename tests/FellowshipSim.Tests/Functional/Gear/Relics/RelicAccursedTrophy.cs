using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Tests.Functional;

public class RelicAccursedTrophy
{
    [Theory]
    [InlineData("Rime", "Wrath of Winter")]
    [InlineData("Ardeos", "Incinerate")]
    [InlineData("Elarion", "Event Horizon")]
    [InlineData("Gunde", "Bloodbound Spirit")]
    [InlineData("Mara", "Matriarch Macabre")]
    [InlineData("Tariq", "Raging Tempest")]
    public void Accursed_Trophy_Ultimate_Gives_20_Percent_Main_Stat_For_20_Seconds(string hero, string ultimate)
    {
        var f = StepFights.Of(hero, relics: [AccursedTrophy.RelicItemId]);
        double plainMainStat = f.MainStat();
        f.FillResources();

        f.Cast(ultimate);
        double start = f.CompletedAt(ultimate);

        using var check = new Checks(f);
        check.Ratio(1.2, f.MainStat() / plainMainStat);
        f.WaitUntil(start + 20 - 0.1);
        check.True(f.Has(AccursedTrophy.Buff));
        f.WaitUntil(start + 20 + 0.1);
        check.False(f.Has(AccursedTrophy.Buff));
    }

    [Fact]
    public void Accursed_Trophy_A_Second_Ultimate_Gives_A_Second_Stack_Of_Drakheims_Absolution()
    {
        var f = StepFights.Of("Rime", relics: [AccursedTrophy.RelicItemId]);
        f.FillResources();

        f.Cast<WrathOfWinter>();
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<WrathOfWinter>();

        Assert.Equal(2, f.Stacks(AccursedTrophy.Buff));
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Bursting Ice")]
    [InlineData("Ice Comet")]
    [InlineData("Ice Blitz")]
    public void Only_The_Ultimate_Gives_Drakheims_Absolution(string ability)
    {
        var f = StepFights.Of("Rime", relics: [AccursedTrophy.RelicItemId]);
        f.FillResources();

        f.Cast(ability);

        Assert.False(f.Has(AccursedTrophy.Buff));
    }
}
