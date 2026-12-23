namespace FellowshipSim.UI.Services;

public sealed class OnlineReportException(bool canRetry = false) : Exception
{
    public bool CanRetry { get; } = canRetry;
}
