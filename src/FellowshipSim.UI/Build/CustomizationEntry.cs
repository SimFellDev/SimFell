using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Build;

public sealed record CustomizationEntry(string Name, string? IconUrl, CodexTooltip? Tooltip)
{
    public static CustomizationEntry Of(string hero, CustomizationCount customization)
    {
        var id = customization.Id;
        var catalog = BuildCatalog.For(hero);
        var name = CustomizationNames.Of(hero, customization);
        return customization.Kind switch
        {
            CustomizationKind.Gems when GemItem.Find(id) is { } gem => new(name, BuildCatalog.GemIconUrl(gem), CodexTooltips.Gem(id)),
            CustomizationKind.GemPower => new(name, BuildCatalog.GemIconUrl((GemColor)id), null),
            CustomizationKind.StatEnchants => new(name, GameIcons.StatEnchants.GetValueOrDefault(id), CodexTooltips.Enchant(hero, id)),
            CustomizationKind.Glyphs => new(name, IconOf(catalog.Glyphs), CodexTooltips.Glyph(id, customization.Count)),
            CustomizationKind.Sigils => new(name, IconOf(catalog.Sigils), CodexTooltips.Sigil(id)),
            CustomizationKind.Aspects => new(name, IconOf(catalog.Aspects), CodexTooltips.Aspect(id)),
            _ => new(name, IconOf(catalog.ProtectiveEnchants), CodexTooltips.ProtectiveEnchant(id)),
        };

        string? IconOf(IReadOnlyList<BuildOption> options) => options.FirstOrDefault(o => o.Id == id)?.IconUrl;
    }
}
