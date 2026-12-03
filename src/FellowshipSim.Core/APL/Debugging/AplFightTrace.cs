using FellowshipSim.Core.Engine;

namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplFightTrace(
    string Hero,
    double FightSeconds,
    IReadOnlyList<AplTraceLine> Lines,
    IReadOnlyList<AplDecision> Decisions,
    IReadOnlyList<CastReport> Casts);
