namespace FellowshipSim.Engine.Ranking;

public static class RankComparison
{
    public static double Gain(RankMeasure measure, RankRow row, RankRow against) =>
        measure == RankMeasure.Ehrps ? against.Mean - row.Mean : row.Mean - against.Mean;

    public static double Margin(RankRow row, RankRow against) => Math.Sqrt(row.Margin * row.Margin + against.Margin * against.Margin);

    public static bool Tie(RankRow row, RankRow against) => Math.Abs(row.Mean - against.Mean) <= Margin(row, against);

    public static int Verdict(RankMeasure measure, RankRow row, RankRow against) => Tie(row, against) ? 0 : Math.Sign(Gain(measure, row, against));
}
