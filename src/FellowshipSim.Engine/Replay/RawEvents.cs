using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

/// <summary>A raw fight's events read in turn: <see cref="ForEach"/>.</summary>
internal static class RawEvents
{
    /// <summary>The action of <see cref="ForEach"/> on each event.</summary>
    public delegate void EventAction(in RawEvent e);

    /// <summary>
    /// Runs <paramref name="action"/> on each event of the raw fight's <c>events</c> array, which starts at
    /// <paramref name="eventsStart"/> (<see cref="RawFightHead.EventsStart"/>), in the array's order. A value of the array
    /// that is no object is passed over.
    /// </summary>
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
