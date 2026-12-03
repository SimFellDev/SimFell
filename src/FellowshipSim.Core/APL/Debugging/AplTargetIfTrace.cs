namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplTargetIfTrace(AplTargetSelection Selection, IReadOnlyList<AplCandidateTrace> Candidates, string? Picked);
