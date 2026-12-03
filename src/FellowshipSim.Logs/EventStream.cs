namespace FellowshipSim.Logs;

internal sealed record EventStream(int SourceId, string DataType, string HostilityType, string FilterExpression);
