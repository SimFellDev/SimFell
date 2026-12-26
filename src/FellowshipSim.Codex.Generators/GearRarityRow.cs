namespace FellowshipSim.Codex.Generators;

internal sealed record GearRarityRow(int Tier, string Name, int ModifierSlots, EquatableArray<int> MaxTempers);
