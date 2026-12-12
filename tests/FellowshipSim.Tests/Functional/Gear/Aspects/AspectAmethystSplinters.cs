using FellowshipSim.Core.Customization.Aspects;

namespace FellowshipSim.Tests.Functional;

public class AspectAmethystSplinters
{
    private const string Splinter = "Amethyst Splinter";

    private static double FirstCrits(StepDriver fight, string ability)
    {
        var hits = fight.Damage(ability);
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
        var fight = StepFights.Of(hero, augmentations: [new(AmethystSplinters.AspectId, rank)]).WithoutDamageSpread();

        fight.Cast(ability, crit: true);
        fight.Wait(3);

        AssertRatio(share / 4, fight.Damage(Splinter)[0].Value / FirstCrits(fight, ability));
    }

    [Fact]
    public void An_Amethyst_Splinter_Ticks_4_Times_Over_8_Seconds()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        fight.Cast("Frost Bolt", crit: true);
        fight.Wait(10);

        var crit = fight.Damage("Frost Bolt")[0].Time.TotalSeconds;
        var ticks = fight.Damage(Splinter);

        using var check = new Checks(fight);
        check.Equal(4, ticks.Count);
        for (var i = 0; i < ticks.Count; i++) check.Seconds(crit + 2 * (i + 1), ticks[i].Time.TotalSeconds, what: $"tick {i + 1}");
        check.Ratio(0.11, ticks.Sum(tick => tick.Value) / FirstCrits(fight, "Frost Bolt"));
    }

    [Fact]
    public void Haste_Adds_Amethyst_Splinter_Ticks()
    {
        var fight = StepFights.Of("Rime", haste: 0.3, augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        fight.Cast("Frost Bolt", crit: true);
        fight.Wait(10);

        var ticks = fight.Damage(Splinter);

        using var check = new Checks(fight);
        var full = FullTicks(8, 2 / 1.3);
        var partial = 8 / (2 / 1.3) - full;
        check.Equal(full + PartialTick(8, 2 / 1.3, 0.1), ticks.Count);
        for (var i = 0; i < ticks.Count; i++)
        {
            var share = i < full ? 0.11 / 4 : 0.11 / 4 * partial;
            check.Ratio(share, ticks[i].Value / FirstCrits(fight, "Frost Bolt"), what: $"tick at {ticks[i].Time.TotalSeconds:F3}s");
        }
        check.Ratio(0.11 * 1.3, ticks.Sum(tick => tick.Value) / FirstCrits(fight, "Frost Bolt"));
    }

    [Fact]
    public void An_Amethyst_Splinter_Never_Crits_And_Is_Not_Raised_Again()
    {
        var fight = StepFights.Of("Rime", crit: 0.5, expertise: 0.5, augmentations: [new(AmethystSplinters.AspectId, 4)])
            .WithoutDamageSpread();

        fight.Cast("Frost Bolt", crit: true);
        fight.Wait(3);

        var tick = fight.Damage(Splinter)[0];

        using var check = new Checks(fight);
        check.Equal(0, tick.CritChance);
        check.Ratio(0.11 / 4, tick.Value / FirstCrits(fight, "Frost Bolt"));
    }

    [Fact]
    public void A_New_Crit_Adds_Its_Share_To_The_Amethyst_Splinter()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(AmethystSplinters.AspectId, 4)]).WithoutDamageSpread();

        fight.Cast("Frost Bolt", crit: true);
        fight.Cast("Frost Bolt", crit: true);
        fight.Wait(1);

        var bolts = fight.Damage("Frost Bolt");
        var timeLeft = bolts[0].Time.TotalSeconds + 8 - bolts[1].Time.TotalSeconds;
        var splinterLeft = 0.11 * bolts[0].Value * timeLeft / 8;

        AssertRatio(1.0, fight.Damage(Splinter)[0].Value / ((splinterLeft + 0.11 * bolts[1].Value) / 4));
    }

    [Fact]
    public void Each_Enemy_Has_Its_Own_Amethyst_Splinter()
    {
        var fight = StepFights.Of("Rime", enemies: 2, augmentations: [new(AmethystSplinters.AspectId, 4)]);

        fight.Cast("Frost Bolt", crit: true, target: fight.Enemies()[0]);
        fight.Cast("Frost Bolt", crit: true, target: fight.Enemies()[1]);
        fight.Wait(10);

        Assert.Equal(2, fight.FirstHitOnEachEnemy(Splinter).Count);
    }
}
