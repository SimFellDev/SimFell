using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Core.Engine;

public sealed class RunSeedConverter : JsonConverter<RunSeed>
{
    public override RunSeed Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString() is { } text && RunSeed.Parse(text) is { } seed ? seed : throw new JsonException("A seed is a whole number or a UUID.");

    public override void Write(Utf8JsonWriter writer, RunSeed value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
