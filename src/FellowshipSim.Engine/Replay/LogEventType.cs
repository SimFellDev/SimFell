using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

[JsonConverter(typeof(LogEventTypeConverter))]
public enum LogEventType
{
    Other,
    Damage,
    Heal,
    BeginCast,
    Cast,
    BeginChannel,
    EndChannel,
}
