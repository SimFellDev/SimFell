using FellowshipSim.Engine;

namespace FellowshipSim.UI.Shared;

public readonly record struct ProfileLinesEdit(string Text, IReadOnlyList<SimProfileProblem> Problems);
