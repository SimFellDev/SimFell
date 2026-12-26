using System.Globalization;

namespace FellowshipSim.Engine.Ranking;

public readonly record struct RankingTotal(RankingKind Kind, long Count, int CandidateLimit)
{
    public const long WarningAbove = 300_000;

    public const long Most = 10_000_000;

    public bool IsAboveTheMost => Count > Most;

    public bool HasWarning => Count > WarningAbove && !IsAboveTheMost;

    public bool HasSample => Kind == RankingKind.BestInBag && Count > CandidateLimit && !IsAboveTheMost;

    public string Text(CultureInfo culture) => Kind switch
    {
        RankingKind.Droptimizer => RankingCount.Items(Count, culture),
        RankingKind.BestInBag => RankingCount.Combinations(Count, culture),
        _ => $"About {RankingCount.Changes(Count, culture)} in the first round",
    };

    public string WarningText(CultureInfo culture) =>
        $"{Text(culture)} take long to sim. {(Kind == RankingKind.BestInBag ? "Uncheck items or lock slots" : "Pick fewer")} for a faster result.";

    public string SampleText(CultureInfo culture) =>
        $"Above {CandidateLimit.ToString("N0", culture)} combinations with different stats, a sample of them is simmed, and a fit to their stats picks the ones to rank.";

    public string MostText(CultureInfo culture) =>
        $"The run cannot start: the bag has {Text(culture)}, and the most is {Most.ToString("N0", culture)}.";
}
