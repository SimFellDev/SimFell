namespace FellowshipSim.UI.Pages;

public enum LogReplayTab { Import, Reviews }

public sealed class LogReplayState
{
    public LogReplayTab Tab { get; set; } = LogReplayTab.Import;
}
