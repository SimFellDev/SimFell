using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record DroptimizerResult(SimcProfile Base, SimSettings Settings, DungeonRun Run, IReadOnlyList<string> Dungeons, RankFocus Focus,
    DropCandidates Candidates, RankResult Result, double? LossLimit = null)
{
    public RunGains Gains => new(Run, ExpectedGains.Of(Base.Build, Run, Dungeons, Candidates, Result, Focus, Ranking.LossLimit.Of(LossLimit)));

    public SavedRanking ToSaved() => SavedRanking.Of(RankingKind.Droptimizer, Focus, Result, [.. Candidates.Rows.Select(RowOf)], Settings,
        [.. Candidates.LeftOut.Select(NoteOf)], drops: Gains, lossLimit: LossLimit);

    private SavedRankingRow RowOf(DropCandidate candidate)
    {
        var pieces = candidate.Change.ChangedPieces(Base.Build);
        var piece = pieces.First(p => p.Slot == candidate.Slot);
        var tempers = piece.Tempers;
        var others = pieces.Where(p => p.Slot != candidate.Slot)
            .Select(p => $", with {GearItem.Find(Base.Build.Hero, p.ItemId)?.Name} for {GearSlots.Label(p.Slot)}");
        return new SavedRankingRow(candidate.Id, candidate.Item.Name,
            $"{(candidate.Item.IsTopDrop(piece.ItemLevel, piece.Rarity) ? "Item level" : $"{piece.Rarity}, item level")} {piece.ItemLevel}{(candidate.Item.MaxTempersAt(piece.ItemLevel, piece.Rarity) > 0 ? $", {tempers} {(tempers == 1 ? "temper" : "tempers")}" : "")}{(candidate.Item.WeaponPower is { } power ? $", {power}" : "")}{string.Concat(others)}",
            candidate.Change, Run.DropsItsDungeonsItems ? [.. candidate.Item.Dungeons.Intersect(Dungeons)] : [Run.Title]);
    }

    private static string NoteOf(LeftOutDrop drop) =>
        $"{drop.Item.Name} is left out: the build wears its most Legendaries, and the dungeons picked drop no Regal {GearSlots.Label(drop.LegendarySlot)} item to replace one.";
}
