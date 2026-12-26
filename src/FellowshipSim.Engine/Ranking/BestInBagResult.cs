using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record BestInBagResult(SimcProfile Base, SimSettings Settings, RankFocus Focus, BagCounts Counts, IReadOnlyList<BestInBagCandidate> Candidates, RankResult Result,
    double? LossLimit = null)
{
    private const int MostNamesInLabel = 2;

    private IReadOnlyList<string> Notes => Counts.Screen is { LimitReached: true } screen
        ? [$"More candidates than one run can rank: {screen.Reaching:N0} candidates could be the best by the fit's error, and the best {screen.Picked:N0} of them were simmed. Lock a slot or uncheck items to sim more of them."]
        : [];

    public SavedRanking ToSaved()
    {
        var byId = Candidates.ToDictionary(c => c.Id);
        return SavedRanking.Of(RankingKind.BestInBag, Focus, Result,
            [.. Result.Rows.Take(SavedRanking.MostRows).Select(r => RowOf(byId[r.CandidateId!.Value]))], Settings, Notes, Counts, lossLimit: LossLimit);
    }

    private SavedRankingRow RowOf(BestInBagCandidate candidate)
    {
        var names = candidate.Change.ChangedPieces(Base.Build).Select(p => GearItem.Find(Base.Build.Hero, p.ItemId)?.Name).ToList();
        var more = names.Count - MostNamesInLabel;
        return new SavedRankingRow(candidate.Id,
            $"{string.Join(", ", names.Take(MostNamesInLabel))}{(more > 0 ? $" and {more} more" : "")}",
            $"{names.Count} changed {(names.Count == 1 ? "piece" : "pieces")}{(candidate.Combinations > 1 ? $", {candidate.Combinations:N0} combinations with these stats" : "")}",
            candidate.Change, []);
    }
}
