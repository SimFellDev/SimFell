namespace FellowshipSim.UI.Services;

public sealed class OnlineReportException(string message, bool canRetry = false) : Exception(message)
{
    public bool CanRetry { get; } = canRetry;
}
