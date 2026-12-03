using FellowshipSim.Engine.Jobs;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Replay;

public sealed class ImportPageState
{
    public string Link { get; set; } = "";

    public Report? Report { get; set; }

    public (int FightId, int PlayerId)? Picked { get; set; }

    public bool ShowAllFights { get; set; }

    public MessageState Status { get; set; } = MessageState.None;

    public SimJob? ReviewJob { get; set; }

    public string? StartError { get; set; }
}
