using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Ranking;

[JsonConverter(typeof(JsonStringEnumConverter<RankPrecision>))]
public enum RankPrecision { Low = 1, Medium, High }
