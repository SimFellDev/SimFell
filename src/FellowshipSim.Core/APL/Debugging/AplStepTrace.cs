namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplStepTrace(
    int Line,
    int Depth,
    AplStepOutcome Outcome,
    AplNodeTrace? Condition = null,
    AplTargetIfTrace? TargetIf = null,
    string? Target = null,
    double? Value = null,
    string? Refusal = null);
