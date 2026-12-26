using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankOptions(IReadOnlyList<RankStage> Stages, RankFocus Focus, int FullResults, LossLimit? LossLimit = null)
{
    public const int DefaultFullResults = 10;

    [JsonIgnore]
    public RankMeasure Measure => Focus.Measure;

    public static RankOptions For(RankingKind kind, string hero, SimSettings settings, int candidates, RankFocus? focus = null,
        double? lossLimit = null)
    {
        var picked = focus ?? RankFocus.DefaultOf(hero, settings);
        return new RankOptions(RankPlan.For(kind, hero, settings, candidates, picked).Stages, picked, DefaultFullResults, Ranking.LossLimit.Of(lossLimit));
    }
}
