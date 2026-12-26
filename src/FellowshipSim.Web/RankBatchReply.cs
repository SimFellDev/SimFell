using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Web;

public sealed record RankBatchReply(IReadOnlyList<RankWorkResult>? Results, string? Error);
