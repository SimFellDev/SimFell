using System.Globalization;
using System.Runtime.CompilerServices;
using Xunit.Sdk;

namespace FellowshipSim.Tests.Functional;

public sealed class Checks(StepDriver? fight = null) : IDisposable
{
    private readonly List<string> _failures = [];

    public void True(bool condition, [CallerArgumentExpression(nameof(condition))] string what = "", [CallerLineNumber] int line = 0)
    {
        if (!condition) Fail(line, $"{what} is false");
    }

    public void False(bool condition, [CallerArgumentExpression(nameof(condition))] string what = "", [CallerLineNumber] int line = 0)
    {
        if (condition) Fail(line, $"{what} is true");
    }

    public void Equal(double expected, double actual, double tolerance = 1e-9,
        [CallerArgumentExpression(nameof(actual))] string what = "", [CallerLineNumber] int line = 0)
    {
        if (Math.Abs(expected - actual) > tolerance) Fail(line, string.Create(CultureInfo.InvariantCulture, $"{what} is {actual:G6}, expected {expected:G6}"));
    }

    public void Ratio(double expected, double actual, [CallerArgumentExpression(nameof(actual))] string what = "",
        [CallerLineNumber] int line = 0) =>
        Equal(expected, actual, StepAsserts.RatioTolerance, what, line);

    public void Seconds(double expected, double actual, [CallerArgumentExpression(nameof(actual))] string what = "",
        [CallerLineNumber] int line = 0) =>
        Equal(expected, actual, StepAsserts.TimeTolerance, what, line);

    private void Fail(int line, string message) =>
        _failures.Add(fight is null ? $"line {line}: {message}" : string.Create(CultureInfo.InvariantCulture, $"line {line}, at {fight.Seconds():F3}s: {message}"));

    public void Dispose()
    {
        if (_failures.Count > 0)
            throw new XunitException($"{_failures.Count} check(s) failed:{Environment.NewLine}{string.Join(Environment.NewLine, _failures)}");
    }
}
