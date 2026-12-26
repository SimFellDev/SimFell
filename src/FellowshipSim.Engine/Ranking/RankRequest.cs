using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record RankRequest(SimcProfile Base, SimSettings Settings, IReadOnlyList<RankCandidate> Candidates, RankOptions Options);
