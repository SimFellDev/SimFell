namespace FellowshipSim.Logs;

internal readonly record struct PageEvent(int Start, int Length, double? Timestamp, int? SourceId, int? TargetId);
