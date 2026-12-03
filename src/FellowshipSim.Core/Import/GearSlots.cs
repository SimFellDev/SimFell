namespace FellowshipSim.Core.Import;

public static class GearSlots
{
    public static IReadOnlyList<GearSlot> All { get; } = Enum.GetValues<GearSlot>();

    public static GearKind Kind(GearSlot slot) => slot switch
    {
        GearSlot.Ring1 or GearSlot.Ring2 => GearKind.Ring,
        GearSlot.Relic1 or GearSlot.Relic2 => GearKind.Relic,
        _ => Enum.Parse<GearKind>(slot.ToString()),
    };

    public static IEnumerable<GearSlot> Of(GearKind kind) => All.Where(s => Kind(s) == kind);

    public static string Key(GearSlot slot) => slot.ToString().ToLowerInvariant();

    public static string Label(GearSlot slot) => Kind(slot).ToString();
}
