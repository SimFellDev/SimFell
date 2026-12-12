using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ArdeosFireBallDot
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void Fire_Balls_Burn_Ticks_6_Times_For_Equal_Damage_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste).WithoutDamageSpread();

        fight.Cast<FireBall>();
        fight.Wait(20);

        var ticks = fight.Ticks(FireBallDot.EffectId);

        using var check = new Checks(fight);
        check.Equal(6, ticks.Count);
        foreach (var tick in ticks) check.Ratio(1.0, tick.Value / ticks[0].Value, what: $"tick at {tick.Time.TotalSeconds:F3}s");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.05)]
    [InlineData(0.1)]
    [InlineData(0.2)]
    [InlineData(0.3)]
    public void A_Fire_Ball_Recast_At_The_Global_Cooldown_Gives_The_Burn_7_Ticks_With_A_Partial_Last(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste).WithoutDamageSpread();

        fight.Cast<FireBall>();

        fight.Cast<FireBall>();
        fight.Wait(20);

        var ticks = fight.Ticks(FireBallDot.EffectId);

        using var check = new Checks(fight);
        check.Equal(7, ticks.Count);
        foreach (var tick in ticks.Take(6)) check.Ratio(1.0, tick.Value / ticks[0].Value, what: $"tick at {tick.Time.TotalSeconds:F3}s");
        check.True(ticks[6].Value < ticks[0].Value);
    }

    [Theory]
    [InlineData(0.0, 0.0)]
    [InlineData(0.0, 1.0)]
    [InlineData(0.05, 0.0)]
    [InlineData(0.05, 1.0)]
    [InlineData(0.1, 0.0)]
    [InlineData(0.1, 1.0)]
    [InlineData(0.2, 0.0)]
    [InlineData(0.2, 1.0)]
    [InlineData(0.3, 0.0)]
    [InlineData(0.3, 1.0)]
    public void Wildfire_Gives_The_Burn_8_Ticks_The_Last_About_35_Percent(double haste, double wildfireDelay)
    {
        var fight = StepFights.Ardeos(haste: haste).WithoutDamageSpread();

        fight.Cast<FireBall>();
        fight.Wait(wildfireDelay);

        fight.Cast<Wildfire>();
        fight.Wait(20);

        var ticks = fight.Ticks(FireBallDot.EffectId);

        using var check = new Checks(fight);
        check.Equal(8, ticks.Count);
        foreach (var tick in ticks.Take(7)) check.Ratio(1.0, tick.Value / ticks[0].Value, what: $"tick at {tick.Time.TotalSeconds:F3}s");
        check.Equal(0.35, ticks[7].Value / ticks[0].Value, 0.02);
    }
}
