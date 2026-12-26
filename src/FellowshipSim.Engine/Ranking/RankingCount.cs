using System.Globalization;

namespace FellowshipSim.Engine.Ranking;

public static class RankingCount
{
    public static string Candidates(long count, CultureInfo culture) => Text(count, "candidate", culture);

    public static string Combinations(long count, CultureInfo culture) => Text(count, "combination", culture);

    public static string Rounds(long count, CultureInfo culture) => Text(count, "round", culture);

    public static string Tempers(int count, CultureInfo culture) => Text(count, "temper", culture);

    public static string Minutes(double minutes, CultureInfo culture) => Text((long)Math.Max(1, Math.Ceiling(minutes)), "minute", culture);

    private static string Text(long count, string noun, CultureInfo culture) => $"{count.ToString("N0", culture)} {noun}{(count == 1 ? "" : "s")}";
}
