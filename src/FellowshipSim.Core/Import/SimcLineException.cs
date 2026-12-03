namespace FellowshipSim.Core.Import;

public sealed class SimcLineException(string part, int line, string text, string problem)
    : FormatException($"{part} line {line} '{text}': {problem}.")
{
    public int Line { get; } = line;
    public string Problem { get; } = problem;
}
