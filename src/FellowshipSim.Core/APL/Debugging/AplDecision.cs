namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplDecision(
    double Time,
    AplHeroState State,
    IReadOnlyList<AplStepTrace> Steps,
    int? CastLine,
    string? Cast,
    string? Target);
