using System.Text.Json;
using System.Text.Json.Serialization;

namespace FellowshipSim.Engine;

public sealed record SimStreamLine(SimProgress? Progress = null, SimResult? Result = null, string? Error = null)
{
    public const string ContentType = "application/x-ndjson";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerOptions.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
