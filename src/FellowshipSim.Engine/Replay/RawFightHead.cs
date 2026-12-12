using System.Text.Json;

namespace FellowshipSim.Engine.Replay;

internal sealed class RawFightHead
{
    private static readonly string[] Names = [RawFightFile.ReportCode, RawFightFile.ReportStartTime, RawFightFile.Fight, RawFightFile.MasterData];

    private readonly JsonElement[] _values = new JsonElement[Names.Length];

    public int EventsStart { get; private set; } = -1;

    public RawFightValue this[string name] => new(_values[Array.IndexOf(Names, name)]);

    public static RawFightHead Read(ReadOnlySpan<byte> rawFight)
    {
        var head = new RawFightHead();
        var reader = new Utf8JsonReader(rawFight);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) throw new ArgumentException("The raw fight is empty.");
        var seen = 0;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            if (reader.ValueTextEquals(RawFightFile.Events))
            {
                reader.Read();
                head.EventsStart = reader.TokenType == JsonTokenType.StartArray ? (int)reader.TokenStartIndex : -1;
                if (seen == Names.Length) break;
                reader.Skip();
                continue;
            }
            var at = Names.Length - 1;
            while (at >= 0 && !reader.ValueTextEquals(Names[at])) at--;
            reader.Read();
            if (at < 0)
            {
                reader.Skip();
                continue;
            }
            if (head._values[at].ValueKind == JsonValueKind.Undefined) seen++;
            head._values[at] = JsonDocument.ParseValue(ref reader).RootElement;
        }
        return head;
    }
}
