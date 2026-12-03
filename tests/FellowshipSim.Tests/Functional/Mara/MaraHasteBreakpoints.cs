using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Tests.Functional;

public class MaraHasteBreakpoints
{
    [Theory]
    [InlineData(1, 0.1)]
    [InlineData(1, 0.2)]
    [InlineData(1, 0.3)]
    [InlineData(2, 0.1)]
    [InlineData(2, 0.25)]
    [InlineData(2, 0.5)]
    public void The_Bleed_Ticks_Floor_Of_Duration_Over_Period_Times_1_Plus_Haste_Plus_A_Partial(int points, double haste)
    {
        double duration = 12 + 3 * points;
        double tick = 3 / (1 + haste);
        var f = StepFights.Mara(haste: haste).WithoutDamageSpread();
        f.Set(Mara.ComboPoints, points);

        f.Cast<HemorrhagingStrike>();
        f.Wait(duration + 5);
        var ticks = f.Damage("Hemorrhage");

        using var check = new Checks(f);
        check.Equal(FullTicks(duration, tick) + PartialTick(duration, tick, 0.1), ticks.Count);
        check.Equal(duration * (1 + haste) / 3, ticks.Sum(t => t.Value) / ticks[0].Value, 0.01);
    }

    [Theory]
    [InlineData(0.05)]
    [InlineData(0.15)]
    [InlineData(0.25)]
    [InlineData(0.35)]
    public void Seething_Poison_Ticks_Floor_Of_60_Over_Period_Times_1_Plus_Haste_Plus_A_Partial(double haste)
    {
        double tick = 2 / (1 + haste);
        var f = StepFights.Mara(haste: haste);

        f.Cast<BroodingShadows>();
        f.Cast<WidowsBite>();

        f.Wait(65);

        Assert.Equal(FullTicks(60, tick) + PartialTick(60, tick, 0.1), f.Damage("Seething Poison").Count);
    }

    [Fact]
    public void Volatile_Poison_Rolls_A_Duration_Between_6_And_8_Seconds()
    {
        var rolls = new List<(double Min, double Max, double Seconds)>();
        for (int seed = 1; seed <= 20; seed++)
        {
            var f = StepFights.Mara(seed: seed);
            var durations = f.ForceDurations(_ => null);

            f.Cast<BroodingShadows>();
            f.Cast<StealthSkitteringBlades>();

            rolls.AddRange(durations.Rolls);
        }

        using var check = new Checks();
        check.Equal(20, rolls.Count, what: "one roll per application");
        check.True(rolls.All(roll => roll.Min == 6 && roll.Max == 8), what: "every roll's range is 6 to 8 seconds");
        check.True(rolls.All(roll => roll.Seconds is >= 6 and <= 8), what: "every duration is from 6 to 8 seconds");
        check.True(rolls.Max(roll => roll.Seconds) - rolls.Min(roll => roll.Seconds) > 0.5, what: "the durations differ");
    }

    [Theory]
    [InlineData(6.0, 0.0)]
    [InlineData(6.0, 0.13)]
    [InlineData(6.0, 0.3)]
    [InlineData(7.0, 0.0)]
    [InlineData(7.0, 0.13)]
    [InlineData(7.0, 0.3)]
    [InlineData(8.0, 0.0)]
    [InlineData(8.0, 0.13)]
    [InlineData(8.0, 0.3)]
    public void Volatile_Poison_Ticks_Floor_Of_Duration_Over_Period_Plus_A_Partial(double duration, double haste)
    {
        double period = duration / 6 / (1 + haste);
        var f = StepFights.Mara(haste: haste);
        f.ForceDurations(_ => duration);

        f.Cast<BroodingShadows>();
        f.Cast<StealthSkitteringBlades>();

        f.Wait(10);

        using var check = new Checks(f);
        check.Equal(FullTicks(duration, period) + PartialTick(duration, period, 0.1), f.Ticks(VolatilePoison.EffectId).Count);
        check.Equal(1, f.Ticks(VolatilePoison.EruptionEffectId).Count);
    }
}
