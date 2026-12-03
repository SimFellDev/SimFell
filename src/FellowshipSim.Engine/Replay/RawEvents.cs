using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal static class RawEvents
{
    public delegate void EventAction(in RawEvent e);

    public static void ForEach(ReadOnlyMemory<byte> raw, int eventsStart, EventAction action)
    {
        var reader = new Utf8JsonReader(raw.Span[eventsStart..]);
        reader.Read();
        while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
        {
            if (reader.TokenType is JsonTokenType.StartArray) reader.Skip();
            if (reader.TokenType != JsonTokenType.StartObject) continue;
            var e = RawEvent.Read(ref reader, eventsStart);
            action(in e);
        }
    }
}
