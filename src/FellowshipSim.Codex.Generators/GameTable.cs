namespace FellowshipSim.Codex.Generators;

internal sealed record GameTable(string Name, string KeyType, string ValueType, bool IgnoreCase, EquatableArray<TableEntry> Entries);
