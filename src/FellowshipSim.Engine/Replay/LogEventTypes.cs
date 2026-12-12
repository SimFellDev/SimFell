namespace FellowshipSim.Engine.Replay;

public static class LogEventTypes
{
    public const string Damage = "damage";
    public const string Heal = "heal";
    public const string BeginCast = "begincast";
    public const string Cast = "cast";
    public const string BeginChannel = "beginchannel";
    public const string EndChannel = "endchannel";

    public static LogEventType Of(string? text) => text switch
    {
        Damage => LogEventType.Damage,
        Heal => LogEventType.Heal,
        BeginCast => LogEventType.BeginCast,
        Cast => LogEventType.Cast,
        BeginChannel => LogEventType.BeginChannel,
        EndChannel => LogEventType.EndChannel,
        _ => LogEventType.Other,
    };

    public static string? LogText(this LogEventType type) => type switch
    {
        LogEventType.Damage => Damage,
        LogEventType.Heal => Heal,
        LogEventType.BeginCast => BeginCast,
        LogEventType.Cast => Cast,
        LogEventType.BeginChannel => BeginChannel,
        LogEventType.EndChannel => EndChannel,
        _ => null,
    };
}
