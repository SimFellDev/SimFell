namespace FellowshipSim.Core.APL.Debugging;

public sealed record AplNodeTrace(string Text, double Value, bool Truth, bool Skipped, IReadOnlyList<AplNodeTrace> Operands);
