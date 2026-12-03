using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionLegendaries
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_Spirit_Refund_Has_A_50_Percent_Chance_To_Reset_The_Barrage_And_Give_Impending_Heartseeker(bool proc)
    {
        var f = StepFights.Elarion(legendaries: [StarstrikersAscent.ChestItemId]);
        var procs = f.ForceProcs(key => key == Hero.SpiritRefundProc ? true
            : key == StarstrikersAscent.ProcKey ? proc
            : null);

        f.Cast<HeartseekerBarrage>();

        using var check = new Checks(f);
        check.True(procs.ChancesOf(StarstrikersAscent.ProcKey).SequenceEqual([0.5]), "one roll at 50%");
        check.True(f.IsReady<HeartseekerBarrage>() == proc, proc ? "the barrage is ready" : "the barrage is on cooldown");
        check.True(f.Has(ImpendingHeartseeker.Buff) == proc, proc ? "Impending Heartseeker is up" : "no Impending Heartseeker");
    }

    [Fact]
    public void Chained_Refunds_Keep_Impending_Heartseeker_Going_On_Barrages()
    {
        var f = StepFights.Elarion(spirit: 0.25, legendaries: [StarstrikersAscent.ChestItemId]).WithoutDamageSpread();
        f.ForceProcs(key => key == Hero.SpiritRefundProc || key == StarstrikersAscent.ProcKey);

        for (int i = 0; i < 3; i++) f.Cast<HeartseekerBarrage>();
        f.Wait(0.5);

        var arrows = f.Damage<HeartseekerBarrage>();

        using var check = new Checks(f);
        check.Equal(30, arrows.Count);
        for (int k = 1; k < 10; k++) check.Ratio(1.0, arrows[k].Value / arrows[0].Value, what: $"first barrage, arrow {k + 1}");
        for (int barrage = 1; barrage < 3; barrage++)
        for (int k = 1; k < 10; k++)
            check.Ratio((1 + 0.1 * (k + 1)) / 1.1, arrows[barrage * 10 + k].Value / arrows[barrage * 10].Value,
                what: $"barrage {barrage + 1}, arrow {k + 1}");
    }

    [Fact]
    public void Highwind_Arrow_Afflicts_Its_Target_With_Shimmer_For_9_Seconds()
    {
        var f = StepFights.Elarion(legendaries: [Shimmer.HeadItemId]);

        f.Cast<HighwindArrow>();
        double end = f.Damage<HighwindArrow>().Single().Time.TotalSeconds + 9.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(Shimmer.Debuff, on: f.Enemy));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(Shimmer.Debuff, on: f.Enemy));
    }

    [Fact]
    public void Highwind_Arrow_Ricochets_Afflict_Their_Enemies_With_Shimmer()
    {
        var f = StepFights.Elarion(enemies: 4, legendaries: [Shimmer.HeadItemId]);

        f.Cast<HighwindArrow>();
        f.Wait(0.5);

        var shimmered = f.Enemies().Where(enemy => f.Has(Shimmer.Debuff, on: enemy)).ToList();

        using var check = new Checks(f);
        check.Equal(3, f.Damage<HighwindArrow>().Count, what: "hits");
        check.Equal(3, shimmered.Count, what: "enemies with Shimmer");
        check.True(shimmered.Contains(f.Enemy), "the target has Shimmer");
    }

    [Fact]
    public void A_New_Shimmer_Adds_A_Stack_And_Restarts_The_9_Seconds()
    {
        var f = StepFights.Elarion(legendaries: [Shimmer.HeadItemId]);

        f.Cast<HighwindArrow>();
        f.WaitUntil(5.0);
        f.Cast<HighwindArrow>();
        double end = f.Damage<HighwindArrow>().Last().Time.TotalSeconds + 9.0;

        f.WaitUntil(end - 0.1);
        Assert.Equal(2, f.Stacks(Shimmer.Debuff, on: f.Enemy));
        f.WaitUntil(end + 0.1);
        Assert.Equal(0, f.Stacks(Shimmer.Debuff, on: f.Enemy));
    }

    [Fact]
    public void Each_Shimmer_Stack_Raises_Damage_By_8_Percent_Up_To_3_Stacks()
    {
        var f = StepFights.Elarion(legendaries: [Shimmer.HeadItemId]).WithoutDamageSpread();

        for (int i = 0; i < 5; i++)
        {
            f.ResetCooldown<HighwindArrow>();
            f.Set(Elarion.Focus, 100);
            f.Cast<HighwindArrow>();
        }

        var arrows = f.Damage<HighwindArrow>();
        double[] expected = [1.0, 1.08, 1.16, 1.24, 1.24];

        using var check = new Checks(f);
        check.Equal(5, arrows.Count);
        for (int k = 1; k < arrows.Count; k++) check.Ratio(expected[k], arrows[k].Value / arrows[0].Value, what: $"arrow {k + 1}");
        check.Equal(3, f.Stacks(Shimmer.Debuff, on: f.Enemy));
    }

    private static bool VolleyFalling(StepDriver f) => f.Ability<StarfallVolley>().ActiveCount > 0;

    [Theory]
    [InlineData(false, 8.0)]
    [InlineData(true, 11.0)]
    public void Astronomers_Hail_Makes_Starfall_Volley_Last_3_Seconds_Longer(bool legendary, double duration)
    {
        var f = StepFights.Elarion(legendaries: legendary ? [AstronomersHail.LegsItemId] : []);

        f.Cast<StarfallVolley>();
        double end = f.CompletedAt("Starfall Volley") + duration;

        f.WaitUntil(end - 0.1);
        Assert.True(VolleyFalling(f));
        f.WaitUntil(end + 0.1);
        Assert.False(VolleyFalling(f));
    }

    [Fact]
    public void Astronomers_Hail_Doubles_Starfall_Volley_Damage_On_Its_Main_Target()
    {
        var f = StepFights.Elarion(enemies: 2, legendaries: [AstronomersHail.LegsItemId]).WithoutDamageSpread();

        f.Cast<StarfallVolley>();
        f.Wait(0.5);

        var strikes = f.Damage<StarfallVolley>();
        double targetDamage = strikes.First(hit => hit.Target == f.Enemy.Name).Value;
        double otherDamage = strikes.First(hit => hit.Target != f.Enemy.Name).Value;

        AssertRatio(2.0, targetDamage / otherDamage);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Each_Multishot_Extends_Starfall_Volley_By_A_Quarter_Of_A_Second(int multishots)
    {
        var f = StepFights.Elarion(legendaries: [AstronomersHail.LegsItemId]);

        f.Cast<StarfallVolley>();
        double end = f.CompletedAt("Starfall Volley") + 11.0 + 0.25 * multishots;
        for (int i = 0; i < multishots; i++)
        {
            f.Set(Elarion.Focus, 100);
            f.Cast<Multishot>();
        }

        f.WaitUntil(end - 0.1);
        Assert.True(VolleyFalling(f));
        f.WaitUntil(end + 0.1);
        Assert.False(VolleyFalling(f));
    }
}
