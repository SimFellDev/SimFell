using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal readonly record struct RawSlice(int Start, int Length, JsonTokenType Token)
{
    public bool IsNone => Token == JsonTokenType.None;

    public ReadOnlySpan<byte> Of(ReadOnlySpan<byte> raw) => raw.Slice(Start, Length);

    public static RawSlice Read(ref Utf8JsonReader reader, int offset)
    {
        var token = reader.TokenType;
        if (token == JsonTokenType.Null) return default;
        int start = (int)reader.TokenStartIndex;
        if (token is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
        return new RawSlice(offset + start, (int)reader.BytesConsumed - start, token);
    }

    public void WriteTo(Utf8JsonWriter writer, ReadOnlySpan<byte> raw)
    {
        switch (Token)
        {
            case JsonTokenType.None:
                writer.WriteNullValue();
                break;
            case JsonTokenType.Number or JsonTokenType.True or JsonTokenType.False:
                writer.WriteRawValue(Of(raw), skipInputValidation: true);
                break;
            case JsonTokenType.String:
                WriteString(writer, raw);
                break;
            default:
                using (var value = JsonDocument.Parse(Of(raw).ToArray())) value.RootElement.WriteTo(writer);
                break;
        }
    }

    public void WriteString(Utf8JsonWriter writer, ReadOnlySpan<byte> raw)
    {
        var text = Of(raw)[1..^1];
        if (text.IndexOf((byte)'\\') < 0)
        {
            writer.WriteStringValue(text);
            return;
        }
        var reader = new Utf8JsonReader(Of(raw));
        reader.Read();
        writer.WriteStringValue(reader.GetString());
    }
}
