using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ArdeosResourceEconomy
{
    private const double ExactCinderTolerance = 0.01;

    private const double CinderTolerance = 0.25;

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void A_Full_Searing_Blaze_Generates_About_15_Cinders_Whatever_The_Haste(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);
        f.Set(Ardeos.Cinders, 0);

        f.Cast<SearingBlaze>();
        f.Wait(40);

        Assert.Equal(15.0, f.Amount(Ardeos.Cinders), CinderTolerance);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void A_Full_Engulfing_Flames_Generates_About_30_Cinders_Whatever_The_Haste(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);
        f.Set(Ardeos.Cinders, 0);

        f.Cast<EngulfingFlames>();
        f.Wait(20);

        Assert.Equal(30.0, f.Amount(Ardeos.Cinders), CinderTolerance);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void A_Searing_Blaze_With_Wildfire_Generates_More_Than_15_Cinders(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);
        f.Set(Ardeos.Cinders, 0);

        f.Cast<SearingBlaze>();
        f.Cast<Wildfire>();
        f.Wait(40);

        using var check = new Checks(f);
        check.True(f.Amount(Ardeos.Cinders) > 15.0 + ExactCinderTolerance);
        check.Equal(16.35, f.Amount(Ardeos.Cinders), CinderTolerance);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void An_Engulfing_Flames_With_Wildfire_Generates_More_Than_30_Cinders(double haste)
    {
        var f = StepFights.Ardeos(haste: haste);
        f.Set(Ardeos.Cinders, 0);

        f.Cast<EngulfingFlames>();
        f.Cast<Wildfire>();
        f.Wait(20);

        using var check = new Checks(f);
        check.True(f.Amount(Ardeos.Cinders) > 30.0 + ExactCinderTolerance);
        check.Equal(39.0, f.Amount(Ardeos.Cinders), CinderTolerance);
    }

    [Theory]
    [InlineData(false, 195.0, 1)]
    [InlineData(true, 203.1, 2)]
    public void Wildfire_Adds_About_8_Cinders_To_Six_Searing_Blazes_Enough_For_An_Ember(bool wildfire, double cinders, int embers)
    {
        var f = StepFights.Ardeos(enemies: 6);
        f.Set(Ardeos.Cinders, 0);

        for (int i = 0; i < 7; i++)
        {
            f.Cast<SearingBlaze>();
            f.Wait(31);
        }

        using var check = new Checks(f);
        check.Equal(105.0, f.Amount(Ardeos.Cinders), ExactCinderTolerance);
        check.Equal(1, f.ArdeosOf().BurningEmbers);

        f.Cast<Apocalypse>();
        if (wildfire) f.Cast<Wildfire>();
        f.Wait(40);

        check.Equal(cinders, f.Amount(Ardeos.Cinders), CinderTolerance);
        check.Equal(embers, f.ArdeosOf().BurningEmbers);
    }

    [Theory]
    [InlineData(false, 90.0, 0)]
    [InlineData(true, 117.0, 1)]
    public void Wildfire_Turns_Pyromanias_Three_Engulfing_Flames_Into_An_Ember(bool wildfire, double cinders, int embers)
    {
        var f = StepFights.Ardeos(enemies: 3);
        f.Set(Ardeos.Cinders, 0);

        f.Cast<Pyromania>();
        if (wildfire) f.Cast<Wildfire>();
        f.Wait(20);

        using var check = new Checks(f);
        check.Equal(cinders, f.Amount(Ardeos.Cinders), CinderTolerance);
        check.Equal(embers, f.ArdeosOf().BurningEmbers);
    }

    [Fact]
    public void Every_100_Cinders_Are_A_Burning_Ember()
    {
        var f = StepFights.Ardeos();

        using var check = new Checks(f);
        f.Set(Ardeos.Cinders, 99);
        check.Equal(0, f.ArdeosOf().BurningEmbers);
        f.Set(Ardeos.Cinders, 250);
        check.Equal(2, f.ArdeosOf().BurningEmbers);
    }

    [Theory]
    [InlineData(6, 0)]
    [InlineData(7, 1)]
    public void Searing_Blazes_That_Tick_Out_Make_An_Ember_From_The_Seventh(int blazes, int embers)
    {
        var f = StepFights.Ardeos(enemies: blazes);
        f.Set(Ardeos.Cinders, 0);

        for (int i = 0; i < blazes; i++) f.Cast<SearingBlaze>(target: f.Enemies()[i]);
        f.Wait(40);

        Assert.Equal(embers, f.ArdeosOf().BurningEmbers);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    public void Engulfing_Flames_That_Tick_Out_Make_An_Ember_From_The_Fourth(int casts, int embers)
    {
        var f = StepFights.Ardeos();
        f.Set(Ardeos.Cinders, 0);

        for (int i = 0; i < casts; i++)
        {
            f.ResetCooldown<EngulfingFlames>();
            f.Cast<EngulfingFlames>();
        }
        f.Wait(20);

        Assert.Equal(embers, f.ArdeosOf().BurningEmbers);
    }

    [Fact]
    public void Detonate_Costs_A_Burning_Ember()
    {
        var f = StepFights.Ardeos();

        f.Cast<SearingBlaze>();

        using var check = new Checks(f);
        f.Set(Ardeos.Cinders, 99);
        check.False(f.TryCast<Detonate>().Succeeded);

        f.Set(Ardeos.Cinders, 250);
        f.Cast<Detonate>();
        check.Equal(100, f.Spends("Cinders").Single().Value, ExactCinderTolerance);
        check.Equal(1, f.ArdeosOf().BurningEmbers);
    }
}
