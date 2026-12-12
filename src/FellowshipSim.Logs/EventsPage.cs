using System.Text.Json;

namespace FellowshipSim.Logs;

internal readonly record struct EventsPage(int DataStart, int DataLength, double? NextPageTimestamp)
{
    public static EventsPage? Read(ReadOnlySpan<byte> answer)
    {
        var reader = new Utf8JsonReader(answer);
        reader.Read();
        if (!Into(ref reader, "data"u8) || !Into(ref reader, "reportData"u8) || !Into(ref reader, "report"u8) || !Into(ref reader, "events"u8))
        {
            return null;
        }
        int dataStart = -1, dataLength = 0;
        double? next = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool data = reader.ValueTextEquals("data"u8), nextPage = reader.ValueTextEquals("nextPageTimestamp"u8);
            reader.Read();
            if (data && reader.TokenType == JsonTokenType.StartArray)
            {
                dataStart = (int)reader.TokenStartIndex;
                reader.Skip();
                dataLength = (int)reader.BytesConsumed - dataStart;
            }
            else if (data) dataStart = -1;
            else if (nextPage) next = reader.TokenType == JsonTokenType.Number ? reader.GetDouble() : null;
            reader.Skip();
        }
        return dataStart < 0 ? null : new EventsPage(dataStart, dataLength, next);
    }

    public List<PageEvent> Events(ReadOnlySpan<byte> answer)
    {
        var data = answer.Slice(DataStart, DataLength);
        var reader = new Utf8JsonReader(data);
        reader.Read();
        var events = new List<PageEvent>();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            var start = (int)reader.TokenStartIndex;
            reader.Skip();
            var length = (int)reader.BytesConsumed - start;
            var (timestamp, source, target) = Actors(data.Slice(start, length));
            events.Add(new PageEvent(DataStart + start, length, timestamp, source, target));
        }
        return events;
    }

    public static void WriteEvent(ReadOnlySpan<byte> value, Utf8JsonWriter writer)
    {
        if (value.IndexOfAny((byte)'\n', (byte)'\r') < 0) writer.WriteRawValue(value, skipInputValidation: true);
        else
        {
            using var document = JsonDocument.Parse(value.ToArray());
            document.RootElement.WriteTo(writer);
        }
    }

    private static EventActors Actors(ReadOnlySpan<byte> value)
    {
        var reader = new Utf8JsonReader(value);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return new EventActors(null, null, null);
        double? timestamp = null;
        int? source = null, target = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            bool isTimestamp = reader.ValueTextEquals("timestamp"u8), isSource = reader.ValueTextEquals("sourceID"u8),
                isTarget = reader.ValueTextEquals("targetID"u8);
            reader.Read();
            if (reader.TokenType == JsonTokenType.Number)
            {
                if (isTimestamp) timestamp = reader.GetDouble();
                else if (isSource) source = reader.GetInt32();
                else if (isTarget) target = reader.GetInt32();
            }
            reader.Skip();
        }
        return new EventActors(timestamp, source, target);
    }

    private static bool Into(ref Utf8JsonReader reader, ReadOnlySpan<byte> name)
    {
        if (reader.TokenType != JsonTokenType.StartObject) return false;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var found = reader.ValueTextEquals(name);
            reader.Read();
            if (found) return reader.TokenType == JsonTokenType.StartObject;
            reader.Skip();
        }
        return false;
    }

    private readonly record struct EventActors(double? Timestamp, int? Source, int? Target);
}
