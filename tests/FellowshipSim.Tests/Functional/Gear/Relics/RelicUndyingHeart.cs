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
        var f = StepFights.Of(hero, relics: [UndyingHeart.RelicItemId]);
        f.ForceProcs(key => key == UndyingHeart.ProcKey ? true : null);
        f.FillResources();

        f.Cast(ability);
        double start = f.CompletedAt(ability);

        using var check = new Checks(f);
        check.Equal(0.25, f.Haste());
        f.WaitUntil(start + 20 - 0.1);
        check.True(f.Has(UndyingHeart.Buff));
        f.WaitUntil(start + 20 + 0.1);
        check.False(f.Has(UndyingHeart.Buff));
    }
}
