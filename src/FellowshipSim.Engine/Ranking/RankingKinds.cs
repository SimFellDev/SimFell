namespace FellowshipSim.Engine.Ranking;

public static class RankingKinds
{
    public static string Title(RankingKind kind) => kind switch
    {
        RankingKind.Droptimizer => "Droptimizer",
        RankingKind.BestInBag => "Best in bag",
        _ => "Customization optimizer",
    };
}
