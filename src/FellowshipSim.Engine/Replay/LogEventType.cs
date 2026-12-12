using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(LogEventTypeConverter))]
public enum LogEventType
{
    Other,
    [JsonStringEnumMemberName(LogEventTypes.Damage)] Damage,
    [JsonStringEnumMemberName(LogEventTypes.Heal)] Heal,
    [JsonStringEnumMemberName(LogEventTypes.BeginCast)] BeginCast,
    [JsonStringEnumMemberName(LogEventTypes.Cast)] Cast,
    [JsonStringEnumMemberName(LogEventTypes.BeginChannel)] BeginChannel,
    [JsonStringEnumMemberName(LogEventTypes.EndChannel)] EndChannel,
}
