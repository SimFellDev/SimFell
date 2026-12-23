namespace FellowshipSim.ReportsService;

public sealed record SwitchEvent(string? Action, IReadOnlyList<SwitchEvent.Record>? Records)
{
    public string? Topic => Records is [{ Sns: { } message }, ..] ? message.TopicArn : null;

    public sealed record Record(Notification? Sns);

    public sealed record Notification(string? TopicArn);
}
