namespace FellowshipSim.Engine.Ranking;

public sealed record BagEnumeration(int Distinct, int BesidesWorn, bool ChangesCapacity, IReadOnlyList<BagCandidate>? WithinLimit);
