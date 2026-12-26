namespace FellowshipSim.Engine.Ranking;

public static class RankComparison
{
    public static double Gain(RankMeasure measure, RankRow row, RankRow against) =>
        RankFocus.LowerIsBetter(measure) ? against.Mean - row.Mean : row.Mean - against.Mean;

    public static double Margin(RankRow row, RankRow against) =>
        (against.CandidateId == null ? row.GainMargin : null) ?? Math.Sqrt(row.Margin * row.Margin + against.Margin * against.Margin);

    public static bool Tie(RankRow row, RankRow against) => Math.Abs(row.Mean - against.Mean) <= Margin(row, against);

    public static bool TiesTheBest(RankRow row, RankRow best) =>
        row.BestMargin is { } margin ? Math.Abs(row.Mean - best.Mean) <= margin : Tie(row, best);

    public static int Verdict(RankMeasure measure, RankRow row, RankRow against) => Tie(row, against) ? 0 : Math.Sign(Gain(measure, row, against));
}
