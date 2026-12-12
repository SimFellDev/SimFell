using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public sealed class LogEventTypeConverter : JsonConverter<LogEventType>
{
    public override bool HandleNull => true;

    public override LogEventType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => LogEventTypes.Of(reader.GetString()),
        JsonTokenType.Null => LogEventType.Other,
        _ => throw new JsonException(),
    };

    public override void Write(Utf8JsonWriter writer, LogEventType value, JsonSerializerOptions options)
    {
        if (value.LogText() is { } text) writer.WriteStringValue(text);
        else writer.WriteNullValue();
    }
}
