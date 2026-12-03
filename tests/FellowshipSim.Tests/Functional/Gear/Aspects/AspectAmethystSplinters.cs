using FellowshipSim.Core.Customization.Aspects;

namespace FellowshipSim.Tests.Functional;

public class AspectAmethystSplinters
{
    private const string Splinter = "Amethyst Splinter";

    private static double FirstCrits(StepDriver f, string ability)
    {
        var hits = f.Damage(ability);
        return hits.Where(hit => hit.Time == hits[0].Time).Sum(hit => hit.Value);
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 1, 0.04)]
    [InlineData("Rime", "Frost Bolt", 2, 0.06)]
    [InlineData("Rime", "Frost Bolt", 3, 0.08)]
    [InlineData("Rime", "Frost Bolt", 4, 0.11)]
    [InlineData("Ardeos", "Infernal Wave", 4, 0.11)]
    [InlineData("Elarion", "Focused Shot", 4, 0.11)]
    [InlineData("Gunde", "Double Strike", 4, 0.11)]
    [InlineData("Mara", "Skittering Blades", 4, 0.11)]
    [InlineData("Tariq", "Heavy Strike", 4, 0.11)]
    public void A_Critical_Strike_Makes_An_Amethyst_Splinter(string hero, string ability, int rank, double share)
    {
        var f = StepFights.Of(hero, augmentations: [new(AmethystSplinters.AspectId, rank)]).WithoutDamageSpread();

        f.Cast(ability, crit: true);
        f.Wait(3);

        AssertRatio(share / 4, f.Damage(Splinter)[0].Value / FirstCrits(f, ability));
    }

    [Fact]
    public void An_Amethyst_Splinter_Ticks_4_Times_Over_8_Seconds()
    {
        var f = StepFights.Of("Rime", augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        f.Cast("Frost Bolt", crit: true);
        f.Wait(10);

        double crit = f.Damage("Frost Bolt")[0].Time.TotalSeconds;
        var ticks = f.Damage(Splinter);

        using var check = new Checks(f);
        check.Equal(4, ticks.Count);
        for (int i = 0; i < ticks.Count; i++) check.Seconds(crit + 2 * (i + 1), ticks[i].Time.TotalSeconds, what: $"tick {i + 1}");
        check.Ratio(0.11, ticks.Sum(tick => tick.Value) / FirstCrits(f, "Frost Bolt"));
    }

    [Fact]
    public void Haste_Adds_Amethyst_Splinter_Ticks()
    {
        var f = StepFights.Of("Rime", haste: 0.3, augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        f.Cast("Frost Bolt", crit: true);
        f.Wait(10);

        var ticks = f.Damage(Splinter);

        using var check = new Checks(f);
        int full = FullTicks(8, 2 / 1.3);
        double partial = 8 / (2 / 1.3) - full;
        check.Equal(full + PartialTick(8, 2 / 1.3, 0.1), ticks.Count);
        for (int i = 0; i < ticks.Count; i++)
        {
            double share = i < full ? 0.11 / 4 : 0.11 / 4 * partial;
            check.Ratio(share, ticks[i].Value / FirstCrits(f, "Frost Bolt"), what: $"tick at {ticks[i].Time.TotalSeconds:F3}s");
        }
        check.Ratio(0.11 * 1.3, ticks.Sum(tick => tick.Value) / FirstCrits(f, "Frost Bolt"));
    }

    [Fact]
    public void An_Amethyst_Splinter_Never_Crits_And_Is_Not_Raised_Again()
    {
        var f = StepFights.Of("Rime", crit: 0.5, expertise: 0.5, augmentations: [new(AmethystSplinters.AspectId, 4)])
            .WithoutDamageSpread();

        f.Cast("Frost Bolt", crit: true);
        f.Wait(3);

        var tick = f.Damage(Splinter)[0];

        using var check = new Checks(f);
        check.Equal(0, tick.CritChance);
        check.Ratio(0.11 / 4, tick.Value / FirstCrits(f, "Frost Bolt"));
    }

    [Fact]
    public void A_New_Crit_Adds_Its_Share_To_The_Amethyst_Splinter()
    {
        var f = StepFights.Of("Rime", augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        f.Cast("Frost Bolt", crit: true);
        f.Cast("Frost Bolt", crit: true);
        f.Wait(1);

        var bolts = f.Damage("Frost Bolt");
        double timeLeft = bolts[0].Time.TotalSeconds + 8 - bolts[1].Time.TotalSeconds;
        double splinterLeft = 0.11 * bolts[0].Value * timeLeft / 8;

        AssertRatio(1.0, f.Damage(Splinter)[0].Value / ((splinterLeft + 0.11 * bolts[1].Value) / 4));
    }

    [Fact]
    public void Each_Enemy_Has_Its_Own_Amethyst_Splinter()
    {
        var f = StepFights.Of("Rime", enemies: 2, augmentations: [new(AmethystSplinters.AspectId, 4)]);

        f.Cast("Frost Bolt", crit: true, target: f.Enemies()[0]);
        f.Cast("Frost Bolt", crit: true, target: f.Enemies()[1]);
        f.Wait(10);

        Assert.Equal(2, f.FirstHitOnEachEnemy(Splinter).Count);
    }
}
