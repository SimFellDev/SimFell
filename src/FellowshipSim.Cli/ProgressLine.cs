using System.Diagnostics;
using System.Globalization;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Cli;

public sealed class ProgressLine(TextWriter writer, string? profileName = null, int index = 0, int count = 1) : IProgress<SimProgress>, IProgress<RankingProgress>
{
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    private readonly Lock _lock = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private TimeSpan _last = -Interval;
    private int _width;
    private bool _cleared;

    public void Report(SimProgress value)
    {
        var fights = value.TargetError is > 0 ? value.Text : $"{value.CompletedFights:N0}/{value.Fights:N0} fights";
        var text = $"{fights} ({value.Fraction:P0})";
        Write(count > 1 ? $"{profileName} ({index + 1} of {count}): {text}" : text);
    }

    public void Report(RankingProgress value)
    {
        var left = value.Step == RankingStep.Combinations ? "" : $", {RankingCount.Candidates(value.Rank.CandidatesLeft, CultureInfo.CurrentCulture)} left";
        Write($"{value.Text}{left}, {_clock.Elapsed.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)}");
    }

    private void Write(string text)
    {
        lock (_lock)
        {
            if (_cleared || _clock.Elapsed - _last < Interval) return;
            _last = _clock.Elapsed;
            writer.Write('\r' + text.PadRight(_width));
            writer.Flush();
            _width = Math.Max(_width, text.Length);
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _cleared = true;
            if (_width == 0) return;
            writer.Write('\r' + new string(' ', _width) + '\r');
            writer.Flush();
        }
    }
}
