using FellowshipSim.Engine;

namespace FellowshipSim.UI.Services;

public sealed record SavedSim(
    string Id,
    string Title,
    string Hero,
    string ProfileName,
    string Profile,
    int Targets,
    SimResult Result,
    DateTime CreatedAt,
    IReadOnlyList<SimRun>? Runs = null,
    bool Favorite = false,
    SimSettings? Settings = null);

public sealed record SimRun(
    string Label,
    string Detail,
    string Hero,
    string ActionListName,
    string ActionListValue,
    string Profile,
    SimResult Result)
{
    public const string CurrentBuildLabel = "Current build";
}
