using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Reports;

public static class ReportJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerOptions.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new ShortNumberConverter(), new JsonStringEnumConverter<IncomingHitOutcome>() },
    };
}
