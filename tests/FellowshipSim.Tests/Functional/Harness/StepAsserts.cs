global using static FellowshipSim.Tests.Functional.StepAsserts;

namespace FellowshipSim.Tests.Functional;

public static class StepAsserts
{
    public const double RatioTolerance = 0.001;

    public const double TimeTolerance = 0.002;

    public static void AssertRatio(double expected, double actual, double tolerance = RatioTolerance, string? what = null) =>
        Assert.True(Math.Abs(expected - actual) <= tolerance, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what}{(what is null ? "" : ": ")}expected a ratio of {expected:F4}, got {actual:F4}"));

    public static void AssertSeconds(double expected, double actual, double tolerance = TimeTolerance, string? what = null) =>
        Assert.True(Math.Abs(expected - actual) <= tolerance, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what}{(what is null ? "" : ": ")}expected {expected:F3}s, got {actual:F3}s"));
}
