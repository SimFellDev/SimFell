using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record BagRequest(CharacterBuild Worn, BagSelection Selection, bool ArmorCounts, int CandidateLimit);
