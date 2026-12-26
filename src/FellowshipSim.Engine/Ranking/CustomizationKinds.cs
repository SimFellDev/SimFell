using FellowshipSim.Core.Customization;

namespace FellowshipSim.Engine.Ranking;

public static class CustomizationKinds
{
    public static IReadOnlySet<CustomizationKind> All { get; } = Enum.GetValues<CustomizationKind>().ToHashSet();

    public static CustomizationKind Of(ModifierKind kind) => kind switch
    {
        ModifierKind.StatEnchant => CustomizationKind.StatEnchants,
        ModifierKind.GemPower => CustomizationKind.GemPower,
        ModifierKind.Glyph => CustomizationKind.Glyphs,
        ModifierKind.Sigil => CustomizationKind.Sigils,
        _ => CustomizationKind.Aspects,
    };

    public static ModifierKind? ModifierKindOf(CustomizationKind kind) => kind switch
    {
        CustomizationKind.StatEnchants => ModifierKind.StatEnchant,
        CustomizationKind.GemPower => ModifierKind.GemPower,
        CustomizationKind.Glyphs => ModifierKind.Glyph,
        CustomizationKind.Sigils => ModifierKind.Sigil,
        CustomizationKind.Aspects => ModifierKind.Aspect,
        _ => null,
    };

    public static string Title(CustomizationKind kind) => kind switch
    {
        CustomizationKind.Gems => "Gems",
        CustomizationKind.StatEnchants => "Stat enchants",
        CustomizationKind.GemPower => "Gem power bonuses",
        CustomizationKind.Glyphs => "Glyphs",
        CustomizationKind.Sigils => "Sigils",
        CustomizationKind.Aspects => "Aspects",
        _ => "Protective enchants",
    };
}
