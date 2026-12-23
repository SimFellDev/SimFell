namespace FellowshipSim.UI.Services;

public sealed class SavedReportException(bool canRetry = false) : Exception
{
    public bool CanRetry { get; } = canRetry;
}
