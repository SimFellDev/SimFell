using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal sealed class RawFightHead
{
    private static readonly string[] Names = ["report_code", "report_start_time", "fight", "master_data"];

    private readonly JsonElement[] _values = new JsonElement[Names.Length];

    public int EventsStart { get; private set; } = -1;

    public RawFightValue this[string name] => new(_values[Array.IndexOf(Names, name)]);

    public static RawFightHead Read(ReadOnlySpan<byte> rawFight)
    {
        var head = new RawFightHead();
        var reader = new Utf8JsonReader(rawFight);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new ArgumentException("The raw fight is empty.");
        int seen = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals("events"u8))
            {
                reader.Read();
                head.EventsStart = reader.TokenType == JsonTokenType.StartArray ? (int)reader.TokenStartIndex : -1;
                if (seen == Names.Length) break;
                reader.Skip();
                continue;
            }
            int i = Names.Length - 1;
            while (i >= 0 && !reader.ValueTextEquals(Names[i])) i--;
            reader.Read();
            if (i < 0)
            {
                reader.Skip();
                continue;
            }
            if (head._values[i].ValueKind == JsonValueKind.Undefined) seen++;
            head._values[i] = JsonDocument.ParseValue(ref reader).RootElement;
        }
        return head;
    }
}
