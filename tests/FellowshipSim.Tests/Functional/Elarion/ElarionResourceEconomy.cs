using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Tests.Functional;

public class ElarionResourceEconomy
{
    private const double NetTolerance = 0.01;

    private static StepDriver UnderEventHorizon(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<EventHorizon>();
        fight.Set(Elarion.Focus, 100);
        return fight;
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Focus_Regenerates_5_Per_Second_Raised_By_Haste(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Elarion.Focus, 0);

        fight.Wait(4.0);

        Assert.Equal(4.0 * 5 * (1 + haste), fight.Amount(Elarion.Focus), 1e-9);
    }

    [Fact]
    public void Focus_Regeneration_Stops_At_100()
    {
        var fight = StepFights.Elarion();
        fight.Set(Elarion.Focus, 95);

        fight.Wait(10.0);

        Assert.Equal(100, fight.Amount(Elarion.Focus), 1e-9);
    }

    [Fact]
    public void Focus_Gains_Stop_At_100()
    {
        var fight = StepFights.Elarion();
        fight.Set(Elarion.Focus, 90);

        fight.Cast<FocusedShot>();

        using var check = new Checks(fight);
        check.Equal(100, fight.Amount(Elarion.Focus));
        check.Equal(90 + 5 * 1.5 + 20 - 100, fight.Overflows("Focus").Single().Value);
    }

    [Fact]
    public void An_Ability_Cannot_Be_Cast_Without_Enough_Focus()
    {
        var fight = StepFights.Elarion();
        fight.Set(Elarion.Focus, 10);

        var attempt = fight.TryCast<CelestialShot>();

        using var check = new Checks(fight);
        check.False(attempt.Succeeded);
        check.Equal(10, fight.Amount(Elarion.Focus));
        check.Equal(0, fight.Seconds());
    }

    [Fact]
    public void Focused_Shot_Gives_20_Focus_When_The_Cast_Completes()
    {
        var fight = StepFights.Elarion();
        fight.Set(Elarion.Focus, 0);

        fight.Cast<FocusedShot>();

        var gain = fight.Gains("Focus").Single();

        using var check = new Checks(fight);
        check.Equal(20, gain.Value);
        check.Seconds(fight.CompletedAt("Focused Shot"), gain.Time.TotalSeconds);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Focused_Shot_Nets_27_5_Focus(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);
        fight.Set(Elarion.Focus, 0);

        fight.Cast<FocusedShot>();

        Assert.Equal(20 + 5 * 1.5, fight.Amount(Elarion.Focus), NetTolerance);
    }

    [Theory]
    [InlineData(false, 20.0)]
    [InlineData(true, 10.0)]
    public void Deadly_Focus_Halves_Focused_Shots_Focus_To_10(bool deadlyFocus, double gain)
    {
        var fight = StepFights.Elarion(talents: deadlyFocus ? [DeadlyFocus.TalentId] : []);
        fight.Set(Elarion.Focus, 0);

        fight.Cast<FocusedShot>();

        Assert.Equal(gain, fight.Gains("Focus").Single().Value);
    }

    [Theory]
    [InlineData("Celestial Shot", 15.0)]
    [InlineData("Multishot", 20.0)]
    [InlineData("Highwind Arrow", 30.0)]
    [InlineData("Heartseeker Barrage", 30.0)]
    [InlineData("Starfall Volley", 30.0)]
    public void Each_Spender_Costs_Its_Focus(string ability, double cost)
    {
        var fight = StepFights.Elarion();

        fight.Cast(ability);

        Assert.Equal(cost, fight.Spends("Focus").Single().Value);
    }

    [Fact]
    public void Highwind_Arrow_Costs_Its_Focus_When_The_Cast_Completes()
    {
        var fight = StepFights.Elarion();

        fight.Cast<HighwindArrow>();

        AssertSeconds(fight.CompletedAt("Highwind Arrow"), fight.Spends("Focus").Single().Time.TotalSeconds);
    }

    [Theory]
    [InlineData("Celestial Shot", 15.0, 0.0)]
    [InlineData("Celestial Shot", 15.0, 0.2)]
    [InlineData("Celestial Shot", 15.0, 0.5)]
    [InlineData("Multishot", 20.0, 0.0)]
    [InlineData("Multishot", 20.0, 0.2)]
    [InlineData("Multishot", 20.0, 0.5)]
    [InlineData("Starfall Volley", 30.0, 0.0)]
    [InlineData("Starfall Volley", 30.0, 0.2)]
    [InlineData("Starfall Volley", 30.0, 0.5)]
    public void An_Instant_Spender_Costs_Its_Focus_Less_7_5_Net(string ability, double cost, double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast(ability);

        Assert.Equal(100 - cost + 5 * 1.5, fight.Amount(Elarion.Focus), NetTolerance);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Highwind_Arrow_From_Full_Focus_Loses_The_Focus_Regenerated_During_Its_Cast(double haste)
    {
        var fullScenario = StepFights.Elarion(haste: haste);

        fullScenario.Cast<HighwindArrow>();

        var lowScenario = StepFights.Elarion(haste: haste);
        lowScenario.Set(Elarion.Focus, 80);

        lowScenario.Cast<HighwindArrow>();

        using var check = new Checks();
        check.Equal(100 - 30, fullScenario.Amount(Elarion.Focus), NetTolerance);
        check.Equal(80 + 5 * 2.0 - 30, lowScenario.Amount(Elarion.Focus), NetTolerance);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Heartseeker_Barrage_Costs_30_Focus_And_Regenerates_With_Haste(double haste)
    {
        var fight = StepFights.Elarion(haste: haste);

        fight.Cast<HeartseekerBarrage>();

        Assert.Equal(100 - 30 + 5 * (1 + haste) * 2.0, fight.Amount(Elarion.Focus), NetTolerance);
    }

    [Fact]
    public void Celestial_Impetus_Makes_The_Next_Celestial_Shot_Free()
    {
        var fight = StepFights.Elarion();
        var procs = fight.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        fight.Apply(CelestialShot.Impetus);

        fight.Cast<CelestialShot>();

        using var check = new Checks(fight);
        check.Equal(0, fight.Spends("Focus").Count, what: "Focus spends of the free Celestial Shot");
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls of the free Celestial Shot");

        fight.Cast<CelestialShot>();

        check.Equal(2, fight.Damage<CelestialShot>().Count, what: "Celestial Shots");
        check.Equal(15, fight.Spends("Focus").Single().Value);
        check.Equal(1, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls once a Celestial Shot spends");
    }

    [Fact]
    public void Resurgent_Winds_Makes_The_Next_Highwind_Arrow_Free()
    {
        var fight = StepFights.Elarion(talents: [ResurgentWinds.TalentId]);
        var procs = fight.ForceProcs(key => key == ResurgentWinds.ProcKey || key == Hero.SpiritRefundProc ? false : null);
        fight.Apply(ResurgentWinds.Buff);

        fight.Cast<HighwindArrow>();

        using var check = new Checks(fight);
        check.Equal(0, fight.Spends("Focus").Count, what: "Focus spends of the free Highwind Arrow");
        check.Equal(0, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls of the free Highwind Arrow");

        fight.Cast<HighwindArrow>();

        check.Equal(2, fight.CastsCompleted("Highwind Arrow").Count, what: "Highwind Arrows");
        check.Equal(30, fight.Spends("Focus").Single().Value);
        check.Equal(1, procs.ChancesOf(Hero.SpiritRefundProc).Count, what: "Spirit Refund rolls once a Highwind Arrow spends");
    }

    [Theory]
    [InlineData("Skystrider's Supremacy", 3)]
    [InlineData("Fervent Supremacy", 4)]
    [InlineData("Focused Expanse", 2)]
    public void An_Empowered_Multishot_Costs_10_Focus_Instead_Of_20(string empowerment, int empoweredMultishots)
    {
        var fight = StepFights.Elarion(talents: empowerment switch
        {
            "Fervent Supremacy" => [FerventSupremacy.TalentId],
            "Focused Expanse" => [FocusedExpanse.TalentId],
            _ => [],
        });

        if (empowerment == "Focused Expanse") fight.Apply(FocusedExpanse.Buff, stacks: 2);
        else fight.Cast<SkystridersSupremacy>();
        for (var i = 0; i < empoweredMultishots + 1; i++) fight.Cast<Multishot>();

        double[] costs = [.. Enumerable.Repeat(10.0, empoweredMultishots), 20.0];
        Assert.Equal(costs, fight.Spends("Focus").Select(spend => spend.Value));
    }

    [Theory]
    [InlineData("Celestial Shot", 7.5)]
    [InlineData("Multishot", 10.0)]
    [InlineData("Highwind Arrow", 15.0)]
    [InlineData("Heartseeker Barrage", 15.0)]
    [InlineData("Starfall Volley", 15.0)]
    public void Event_Horizon_Halves_Every_Focus_Cost(string ability, double cost)
    {
        var fight = StepFights.Elarion();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();

        fight.Cast(ability);

        Assert.Equal(cost, fight.Spends("Focus").Single().Value);
    }

    [Fact]
    public void Event_Horizon_Halved_Costs_End_After_20_Seconds()
    {
        var fight = StepFights.Elarion();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<EventHorizon>();
        var end = fight.CompletedAt("Event Horizon") + 20.0;

        fight.WaitUntil(end - 0.1);
        fight.Cast<CelestialShot>();
        fight.Cast<CelestialShot>();

        Assert.Equal([7.5, 15.0], fight.Spends("Focus").Select(spend => spend.Value));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void An_Empowered_Multishot_Costs_5_Focus_Under_Event_Horizon(double haste)
    {
        var fight = UnderEventHorizon(haste);

        fight.Cast<SkystridersSupremacy>();
        fight.Set(Elarion.Focus, 50);

        fight.Cast<Multishot>();

        using var check = new Checks(fight);
        check.Equal(5, fight.Spends("Focus").Single().Value);
        check.Equal(50 - 5 + 7.5, fight.Amount(Elarion.Focus), NetTolerance);
    }

    [Theory]
    [InlineData("Celestial Shot", 50.0, 7.5, 0.0)]
    [InlineData("Celestial Shot", 50.0, 7.5, 0.2)]
    [InlineData("Celestial Shot", 50.0, 7.5, 0.5)]
    [InlineData("Multishot", 100.0, 10.0, 0.0)]
    [InlineData("Multishot", 100.0, 10.0, 0.2)]
    [InlineData("Multishot", 100.0, 10.0, 0.5)]
    [InlineData("Starfall Volley", 100.0, 15.0, 0.0)]
    [InlineData("Starfall Volley", 100.0, 15.0, 0.2)]
    [InlineData("Starfall Volley", 100.0, 15.0, 0.5)]
    public void A_Spender_Under_Event_Horizon_Costs_Half_Its_Focus_Less_7_5_Net(string ability, double focus, double halvedCost, double haste)
    {
        var fight = UnderEventHorizon(haste);
        fight.Set(Elarion.Focus, focus);

        fight.Cast(ability);

        Assert.Equal(focus - halvedCost + 5 * 1.5, fight.Amount(Elarion.Focus), NetTolerance);
    }
}
