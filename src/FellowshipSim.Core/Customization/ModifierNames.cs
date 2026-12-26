using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Core.Customization;

public static class ModifierNames
{
    public static string Of(string hero, Modifier modifier) => modifier.Kind switch
    {
        ModifierKind.StatEnchant => StatEnchant.Find(modifier.Id)?.NameFor(GameHeroData.ByName(hero)?.MainStat ?? MainStat.Intellect),
        ModifierKind.GemPower => $"{(GemColor)modifier.Id} gem power",
        ModifierKind.Glyph => Catalog.CreateGlyph(modifier.Id, 1)?.Name,
        _ => Catalog.CreateAugmentation(modifier.Id, 1)?.Name,
    } ?? $"{modifier.Kind} {modifier.Id}";
}
