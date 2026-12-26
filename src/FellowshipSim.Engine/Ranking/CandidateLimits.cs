using System.Globalization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record CandidateLimits(int Dps, int Ehrps, int Hps)
{
    public static CandidateLimits Desktop { get; } = new(18_000, 1_180, 1_660);

    public static CandidateLimits Server { get; } = new(18_000, 1_120, 1_440);

    public static CandidateLimits Browser { get; } = new(5_100, 230, 300);

    public static int Smallest { get; } = Enum.GetValues<RankMeasure>().Min(Browser.For);

    public const double StageOneMinutesAtLimit = 10;

    public const int MeasuredThreads = 8;

    private const long HpsLimitFightsOfCandidate = 900;

    private const double HpsLimitFightsPerSecond = 1_870;

    private readonly record struct LimitFights(long OfCandidate, double PerSecond);

    private static LimitFights LimitFightsOf(RankMeasure measure)
    {
        if (measure == RankMeasure.Hps) return new LimitFights(HpsLimitFightsOfCandidate, HpsLimitFightsPerSecond);
        var reference = MeasuredFights.ReferenceOf(measure);
        return new LimitFights(ExpectedFights.OfCandidate(RankOptions.StagesFor(measure)[0], reference), reference.FightsPerSecond);
    }

    public double Minutes(string hero, RankMeasure measure, long fights, int threads, double seconds)
    {
        var limit = LimitFightsOf(measure);
        return StageOneMinutesAtLimit * fights / (For(measure) * (double)limit.OfCandidate)
            * limit.PerSecond / MeasuredFights.Of(hero, measure).FightsPerSecond
            * MeasuredThreads / threads * seconds / MeasuredFights.SpeedSeconds;
    }

    public string DroptimizerTimeText(CharacterBuild build, SimSettings settings, DropCandidates candidates, int threads, CultureInfo culture)
    {
        var minutes = Minutes(build.Hero, RankOptions.For(build.Hero, settings).Measure, ExpectedFights.OfDroptimizer(build, settings, candidates), threads, settings.DurationSeconds);
        return $"Expected time: about {RankingCount.Minutes(minutes, culture)}";
    }

    public int For(RankMeasure measure) => measure switch
    {
        RankMeasure.Dps => Dps,
        RankMeasure.Ehrps => Ehrps,
        RankMeasure.Hps => Hps,
        _ => throw new ArgumentOutOfRangeException(nameof(measure), measure, null),
    };
}
