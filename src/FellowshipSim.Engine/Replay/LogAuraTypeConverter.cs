using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public sealed class LogAuraTypeConverter : JsonConverter<LogAuraType>
{
    public override bool HandleNull => true;

    public override LogAuraType Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => LogAuraTypes.Of(reader.GetString()),
        JsonTokenType.Null => LogAuraType.Other,
        _ => throw new JsonException(),
    };

    public override void Write(Utf8JsonWriter writer, LogAuraType value, JsonSerializerOptions options)
    {
        if (value.LogText() is { } text) writer.WriteStringValue(text);
        else writer.WriteNullValue();
    }
}
