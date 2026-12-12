using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public sealed class CommandKindConverter : JsonConverter<CommandKind>
{
    public override bool HandleNull => true;

    public override CommandKind Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.TokenType switch
    {
        JsonTokenType.String => CommandKindText.Of(reader.GetString()),
        JsonTokenType.Null => CommandKind.Other,
        _ => throw new JsonException(),
    };

    public override void Write(Utf8JsonWriter writer, CommandKind value, JsonSerializerOptions options) => writer.WriteStringValue(value.LogText());
}
