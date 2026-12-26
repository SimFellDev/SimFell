namespace FellowshipSim.Codex.Generators;

internal sealed record GearLevels(int Step, int Top, int FirstLegendary, int TopLegendary, EquatableArray<int> StaminaPerTemper, EquatableArray<int> StatEnchantRatings,
    EquatableArray<GearRarityRow> Rarities, EquatableArray<NamedLevel> FirstOfSlot, EquatableArray<NamedLevel> Modifiers, int WeaponTree, int NecklaceTree,
    EquatableArray<GearStatRow> Stats, EquatableArray<GearArmorRow> Armor);
