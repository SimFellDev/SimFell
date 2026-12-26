using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Web;

public sealed record RankMeasureReply(RankResult? Result, string? Error, double Seconds, double? SecondsToCancel);
