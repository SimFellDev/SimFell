using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Tests.Functional;

public class RelicUndyingHeart
{
    [Theory]
    [InlineData("Rime", "Frost Bolt")]
    [InlineData("Ardeos", "Infernal Wave")]
    [InlineData("Elarion", "Focused Shot")]
    [InlineData("Gunde", "Double Strike")]
    [InlineData("Mara", "Skittering Blades")]
    [InlineData("Tariq", "Heavy Strike")]
    public void Undying_Heart_Gives_25_Percent_Haste_For_20_Seconds(string hero, string ability)
    {
        var fight = StepFights.Of(hero, relics: [UndyingHeart.RelicItemId]);
        fight.ForceProcs(key => key == UndyingHeart.ProcKey ? true : null);
        fight.FillResources();

        fight.Cast(ability);
        var start = fight.CompletedAt(ability);

        using var check = new Checks(fight);
        check.Equal(0.25, fight.Haste());
        fight.WaitUntil(start + 20 - 0.1);
        check.True(fight.Has(UndyingHeart.Buff));
        fight.WaitUntil(start + 20 + 0.1);
        check.False(fight.Has(UndyingHeart.Buff));
    }
}
