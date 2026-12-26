namespace FellowshipSim.Engine.Ranking;

public sealed record RankStage(double TargetError, int MostFights, int MostSurvivors, RankReach SurvivorsReach = RankReach.Leader)
{
    public bool Ends(TargetErrorMoments moments) =>
        moments.Fights.Count > 0 && (moments.Fights.Count >= MostFights || moments.Reached(TargetError));

    public long ExpectedFights(TargetErrorMoments moments)
    {
        var fights = moments.Fights.Count;
        if (Ends(moments)) return fights;
        var next = fights + RankSims.ChunkFights;
        if (fights == 0 || TargetError <= 0) return Math.Max(next, TargetError > 0 ? 0 : MostFights);
        var share = moments.MarginPercent / TargetError;
        return Math.Max(next, (long)Math.Min(MostFights, Math.Ceiling(fights * share * share)));
    }
}
