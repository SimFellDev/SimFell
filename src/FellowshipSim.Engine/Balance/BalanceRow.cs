using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Balance;

public sealed record BalanceRow(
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
