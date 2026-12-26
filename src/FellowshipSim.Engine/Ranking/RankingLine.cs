using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankingLine(int Place, RankRow Result, SavedRankingRow Row, IReadOnlyList<GearPiece> Pieces, bool TiesTheBest, bool HasReport,
    RankGain? OverTheLimit = null);
