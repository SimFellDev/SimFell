using System.Globalization;

namespace FellowshipSim.Engine.Ranking;

public static class RankingCount
{
    public static string Candidates(long count, CultureInfo culture) => Text(count, "candidate", culture);

    public static string Items(long count, CultureInfo culture) => Text(count, "item", culture);

    public static string Combinations(long count, CultureInfo culture) => Text(count, "combination", culture);

    public static string Changes(long count, CultureInfo culture) => Text(count, "change", culture);

    public static string Rounds(long count, CultureInfo culture) => Text(count, "round", culture);

    public static string Tempers(int count, CultureInfo culture) => Text(count, "temper", culture);

    private static string Text(long count, string noun, CultureInfo culture) => $"{count.ToString("N0", culture)} {noun}{(count == 1 ? "" : "s")}";
}
