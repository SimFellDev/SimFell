using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed record Report(
    string Code, string Title, DateTime StartTime, int? SelectedFightId, int? SelectedPlayerId, IReadOnlyList<ReportFight> Fights,
    int? LogVersion = null)
{
    public bool CurrentPatch => GamePatch.Current.Covers(StartTime, LogVersion);
}
