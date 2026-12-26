using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine;

public sealed record SimProfileProblem(int? Line, string Problem, LinePlace? At = null)
{
    internal SimProfileProblem Indented(string line) => At is { } place ? this with { At = place.After(line.Length - line.TrimStart().Length) } : this;
}
