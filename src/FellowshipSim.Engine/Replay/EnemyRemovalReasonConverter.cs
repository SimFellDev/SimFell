using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public sealed class EnemyRemovalReasonConverter : JsonConverter<EnemyRemovalReason>
{
    public override EnemyRemovalReason Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String ? EnemyRemovalReasonText.Of(reader.GetString()) : throw new JsonException();

    public override void Write(Utf8JsonWriter writer, EnemyRemovalReason value, JsonSerializerOptions options)
    {
        if (value.LogText() is { } text) writer.WriteStringValue(text);
        else writer.WriteNullValue();
    }
}
