namespace FellowshipSim.Engine.Ranking;

public sealed record RankStage(double TargetError, int MostFights, int MostSurvivors, RankReach SurvivorsReach = RankReach.Leader,
    int FirstFights = RankPrecisions.LeastFights, RankPrecision? Precision = null)
{
    private const double SpareVarianceErrors = 2;

    private const double SquaredErrorOfAVariance = 2;

    public static RankStage Of(RankMeasure measure, RankPrecision precision, double deviationPercent, int candidates, int mostSurvivors = int.MaxValue,
        RankReach reach = RankReach.Leader)
    {
        var stage = new RankStage(RankPrecisions.PercentOf(measure, precision), RankPrecisions.MostFights, mostSurvivors, reach, Precision: precision);
        return stage with { FirstFights = stage.Block(deviationPercent, 0, stage.OfCandidate(candidates)) };
    }

    public readonly record struct Share(double Error, int MostFights);

    public Share OfCandidate(int candidates)
    {
        var ratio = WornFightsPerCandidatesFight(candidates);
        return new Share(TargetError * Math.Sqrt(ratio / (1 + ratio)), MostFights);
    }

    public Share OfWorn(int candidates)
    {
        var ratio = WornFightsPerCandidatesFight(candidates);
        return new Share(TargetError / Math.Sqrt(1 + ratio), TargetError > 0 ? (int)Math.Min(int.MaxValue / 2, MostFights * ratio) : MostFights);
    }

    public static double WornFightsPerCandidatesFight(int candidates) => Math.Sqrt(Math.Max(1, candidates));

    public int Block() => ToChunks(TargetError > 0 ? Math.Min(FirstFights, MostFights) : MostFights);

    public int WornBlock(int candidates) =>
        TargetError > 0 ? InLimits(Block() * WornFightsPerCandidatesFight(candidates), 0, OfWorn(candidates).MostFights) : ToChunks(MostFights);

    public int Block(double deviationPercent, int fights, Share share) =>
        TargetError > 0 ? InLimits(FightsOf(DpsMoments.ConfidenceZScore, deviationPercent, share.Error), fights, share.MostFights) : ToChunks(MostFights);

    public int WithTopUp(double deviationPercent, int fights, Share share)
    {
        var needed = FightsOf(StudentT.ErrorsOf(DpsMoments.ConfidenceZScore, fights - 1), deviationPercent, share.Error);
        if (TargetError <= 0 || fights >= share.MostFights || needed <= fights) return fights;
        var spare = 1 + SpareVarianceErrors * Math.Sqrt(SquaredErrorOfAVariance / fights);
        return InLimits(needed * spare, fights + 1, share.MostFights);
    }

    private static double FightsOf(double errors, double deviationPercent, double error)
    {
        var share = errors * deviationPercent / error;
        return share * share;
    }

    private static int InLimits(double fights, int least, int most) => ToChunks(Math.Clamp(fights, Math.Max(RankPrecisions.LeastFights, least), Math.Max(Math.Max(RankPrecisions.LeastFights, least), most)));

    private static int ToChunks(double fights) => (int)Math.Ceiling(fights / RankSims.ChunkFights) * RankSims.ChunkFights;
}
