using System.Text.Json;
using System.Text.Json.Nodes;

namespace FellowshipSim.Engine.Replay;

internal readonly record struct RawFightValue(JsonElement Element)
{
    public RawFightValue this[string name] =>
        Element.ValueKind == JsonValueKind.Object && Element.TryGetProperty(name, out var value) ? new RawFightValue(value) : default;

    public bool IsNull => Element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null;

    public bool IsArray => Element.ValueKind == JsonValueKind.Array;

    public IEnumerable<RawFightValue> Items => IsArray
        ? Element.EnumerateArray().Where(i => i.ValueKind != JsonValueKind.Null).Select(i => new RawFightValue(i))
        : [];

    public static string Str(RawFightValue value) => value.Element.ValueKind == JsonValueKind.String ? value.Element.GetString()! : "";

    public static int? Int(RawFightValue value) =>
        value.Element.ValueKind is JsonValueKind.Number or JsonValueKind.String or JsonValueKind.True or JsonValueKind.False ? (int)Num(value) : null;

    public static double Num(RawFightValue value) => value.Element.ValueKind == JsonValueKind.Number && value.Element.TryGetDouble(out var number) ? number : 0;

    public static bool True(RawFightValue value) => value.Element.ValueKind == JsonValueKind.True;

    public static JsonNode? Copy(RawFightValue value) => value.IsNull ? null : JsonNode.Parse(value.Element.GetRawText());
}
