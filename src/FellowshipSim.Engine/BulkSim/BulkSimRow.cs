using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.BulkSim;

public sealed record BulkSimRow(
    string Hero,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Role>))] Role Role,
    string Color,
    string Portrait,
    string ProfileName,
    string Profile,
    int Iterations,
    double Dps,
    double DpsMargin,
    double? Hps = null,
    double? Dtps = null);
