using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public sealed record BestInBagCandidate(int Id, int Combinations, BuildChange Change);
