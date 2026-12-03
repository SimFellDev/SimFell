using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Tests.Functional;

public class SigilWillfulMomentum
{
    private static StepDriver Fight(string hero, int rank)
    {
        var f = StepFights.Of(hero, augmentations: StepFights.Ranked(WillfulMomentum.SigilId, rank));
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        f.FillResources();
        f.Set(Hero.SpiritPoints, 0);
        return f;
    }

    [Theory]
    [InlineData("Rime", 1, 7)]
    [InlineData("Rime", 2, 11)]
    [InlineData("Rime", 3, 17)]
    [InlineData("Rime", 4, 23)]
    [InlineData("Ardeos", 4, 23)]
    [InlineData("Elarion", 4, 23)]
    [InlineData("Gunde", 4, 23)]
    [InlineData("Mara", 4, 23)]
    [InlineData("Tariq", 4, 23)]
    public void Willful_Momentum_Adds_Spirit_Rating(string hero, int rank, double rating)
    {
        var f = StepFights.Of(hero, augmentations: [new(WillfulMomentum.SigilId, rank)]);

        Assert.Equal(rating * 0.0016, f.Spirit(), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast", 1, 0.015)]
    [InlineData("Rime", "Glacial Blast", 2, 0.026)]
    [InlineData("Rime", "Glacial Blast", 3, 0.037)]
    [InlineData("Rime", "Glacial Blast", 4, 0.048)]
    [InlineData("Ardeos", "Detonate", 4, 0.048)]
    [InlineData("Elarion", "Highwind Arrow", 4, 0.048)]
    [InlineData("Gunde", "Rupture", 4, 0.048)]
    [InlineData("Mara", "Queen's Fang", 4, 0.048)]
    [InlineData("Tariq", "Skull Crusher", 4, 0.048)]
    public void A_Spirit_Refund_Gives_Willful_Momentums_Main_Stat(string hero, string spender, int rank, double bonus)
    {
        var plainScenario = Fight(hero, rank: 0);
        var momentumScenario = Fight(hero, rank);

        plainScenario.Cast(spender);
        plainScenario.Wait(0.5);
        momentumScenario.Cast(spender);
        momentumScenario.Wait(0.5);

        AssertRatio(1 + bonus, momentumScenario.MainStat() / plainScenario.MainStat());
    }

    [Theory]
    [InlineData("Rime", "Glacial Blast", 1, 0.015)]
    [InlineData("Rime", "Glacial Blast", 4, 0.048)]
    [InlineData("Ardeos", "Detonate", 4, 0.048)]
    [InlineData("Elarion", "Highwind Arrow", 4, 0.048)]
    [InlineData("Gunde", "Rupture", 4, 0.048, Skip = "Per the user: to double check in the game; the engine rolls a Rend cast's Spirit Refund after its first hit")]
    [InlineData("Mara", "Queen's Fang", 4, 0.048)]
    [InlineData("Tariq", "Skull Crusher", 4, 0.048)]
    public void Willful_Momentum_Raises_The_Hit_Of_The_Cast_That_Gave_The_Spirit_Refund(string hero, string spender, int rank, double bonus)
    {
        double FirstHit(bool refund)
        {
            var f = StepFights.Of(hero, augmentations: StepFights.Ranked(WillfulMomentum.SigilId, rank)).WithoutDamageSpread();
            f.ForceProcs(key => key == Hero.SpiritRefundProc ? refund : null);
            f.FillResources();
            f.Set(Hero.SpiritPoints, 0);
            if (spender == "Detonate") f.Cast("Searing Blaze");
            f.Cast(spender);
            f.Wait(3);
            return f.Damage(spender)[0].Value;
        }

        AssertRatio((1 + 0.05) * (1 + bonus), FirstHit(refund: true) / FirstHit(refund: false));
    }

    [Fact]
    public void Willful_Momentum_Lasts_4_Seconds()
    {
        var f = Fight("Rime", rank: 1);

        f.Cast("Glacial Blast");
        f.Wait(0.5);
        double start = f.Gains("Spirit").Last().Time.TotalSeconds;

        f.WaitUntil(start + 4 - 0.1);
        Assert.True(f.Has(WillfulMomentum.Buff));
        f.WaitUntil(start + 4 + 0.1);
        Assert.False(f.Has(WillfulMomentum.Buff));
    }

    [Fact]
    public void A_Second_Spirit_Refund_Restarts_Willful_Momentum()
    {
        var plainScenario = Fight("Rime", rank: 0);
        var momentumScenario = Fight("Rime", rank: 1);

        foreach (var f in new[] { plainScenario, momentumScenario })
        {
            f.Cast("Glacial Blast");
            f.FillResources();
            f.Set(Hero.SpiritPoints, 0);
            f.Cast("Glacial Blast");
            f.Wait(0.5);
        }
        double start = momentumScenario.Gains("Spirit").Last().Time.TotalSeconds;

        using var check = new Checks(momentumScenario);
        check.Ratio(1.015, momentumScenario.MainStat() / plainScenario.MainStat());
        momentumScenario.WaitUntil(start + 4 - 0.1);
        check.True(momentumScenario.Has(WillfulMomentum.Buff));
        momentumScenario.WaitUntil(start + 4 + 0.1);
        check.False(momentumScenario.Has(WillfulMomentum.Buff));
    }
}
