namespace FellowshipSim.Engine;

public sealed record OverrideRecordName(string Slug, string Name, IReadOnlyList<OverrideValueName> Values);
