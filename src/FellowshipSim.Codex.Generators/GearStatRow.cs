namespace FellowshipSim.Codex.Generators;

internal sealed record GearStatRow(string Slot, GearStatPool Pool, int Weight, EquatableArray<int> Amounts);
