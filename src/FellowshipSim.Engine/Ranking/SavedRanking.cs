using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

public sealed record SavedRanking(RankingKind Kind, RankMeasure Measure, RankResult Result, IReadOnlyList<SavedRankingRow> Rows, SimSettings Settings,
    int LeftOutRows, IReadOnlyList<string> Notes, BagCounts? Bag = null, CustomizationSteps? Customizations = null, RunGains? Drops = null,
    RankMeasure? Survival = null, RunDetails? Details = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double? LossLimit = null)
{
    public const int MostRows = 500;

    [JsonIgnore]
    public RankFocus Focus => RankFocus.OfSaved(Measure, Survival);

    public static SavedRanking Of(RankingKind kind, RankFocus focus, RankResult result, IReadOnlyList<SavedRankingRow> rows, SimSettings settings,
        IReadOnlyList<string> notes, BagCounts? bag = null, CustomizationSteps? customizations = null, RunGains? drops = null, double? lossLimit = null)
    {
        var best = result.Rows.Take(MostRows).ToList();
        var byId = rows.ToDictionary(r => r.Id);
        return new SavedRanking(kind, focus.Measure, result with { Rows = best }, [.. best.Select(r => byId[r.CandidateId!.Value])], settings,
            result.Rows.Count - best.Count, notes, bag, customizations, drops, focus.Survival, LossLimit: lossLimit);
    }

    public SavedRanking WithFullResults(int most) =>
        this with { Result = Result with { Results = [.. Result.Results.Where(r => r.CandidateId == null), .. Result.Results.Where(r => r.CandidateId != null).Take(most)] } };
}
