using System.Text.Json.Serialization;

namespace FellowshipSim.EngineServer;

public sealed record EngineErrorReply([property: JsonPropertyName("error")] string Error);
