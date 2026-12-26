using Fellowship.SDK;
using Fellowship.SDK.Client;
using FellowshipSim.Core;
using FellowshipSim.Core.Import;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Build;

public static class CodexTooltips
{
    public static CodexTooltip Ability(BuildEditor editor, int id) =>
        CodexTooltip.Of(id, new AbilityTooltipRequest { Hero = editor.Build.Hero, Stats = Stats(editor), ChangedBy = ChangedBy(editor.Build) },
            CodexTooltipJson.Default.AbilityTooltipRequest);

    public static CodexTooltip Ability(string hero, int id) =>
        CodexTooltip.Of(id, new AbilityTooltipRequest { Hero = hero }, CodexTooltipJson.Default.AbilityTooltipRequest);

    public static CodexTooltip Talent(int id) => CodexTooltip.Of(id, new TalentTooltipRequest(), CodexTooltipJson.Default.TalentTooltipRequest);

    public static CodexTooltip Aspect(int id) => CodexTooltip.Of(id, new AspectTooltipRequest(), CodexTooltipJson.Default.AspectTooltipRequest);

    public static CodexTooltip Sigil(int id) => CodexTooltip.Of(id, new SigilTooltipRequest(), CodexTooltipJson.Default.SigilTooltipRequest);

    public static CodexTooltip ProtectiveEnchant(int id) =>
        CodexTooltip.Of(id, new ProtectiveEnchantTooltipRequest(), CodexTooltipJson.Default.ProtectiveEnchantTooltipRequest);

    public static CodexTooltip Glyph(int id, int rank) =>
        CodexTooltip.Of(id, new GlyphTooltipRequest { EquippedTier = rank > 0 ? rank : null }, CodexTooltipJson.Default.GlyphTooltipRequest);

    public static CodexTooltip Enchant(string hero, int id) =>
        CodexTooltip.Of(id, new EnchantTooltipRequest { Hero = hero }, CodexTooltipJson.Default.EnchantTooltipRequest);

    public static CodexTooltip Gem(int id) => CodexTooltip.Of(id, new GemTooltipRequest(), CodexTooltipJson.Default.GemTooltipRequest);

    public static CodexTooltip Item(string hero, GearItem item, int tempers) =>
        CodexTooltip.Of(item.Id, new ItemTooltipRequest { Hero = hero, ItemLevel = item.ItemLevel, Upgrades = Math.Clamp(tempers, 0, item.MaxTempers) },
            CodexTooltipJson.Default.ItemTooltipRequest);

    public static CodexTooltip Item(string hero, GearItem item, BagItem held) =>
        CodexTooltip.Of(item.Id, new ItemTooltipRequest
        {
            Hero = hero,
            ItemLevel = held.ItemLevel,
            Upgrades = held.Tempers,
            Rarity = held.Rarity == item.Rarity ? null : held.Rarity.ToString(),
        }, CodexTooltipJson.Default.ItemTooltipRequest);

    public static IReadOnlyDictionary<string, StatRolls> Stats(BuildEditor editor)
    {
        var stats = new Dictionary<string, StatRolls>
        {
            [AttributeNames.Of(editor.Catalog.MainStat)] = Rating(editor.TotalMainStat),
            [AttributeNames.Stamina] = Rating(editor.TotalStamina),
        };
        foreach (var stat in BuildEditor.InGameOrder) stats[AttributeName(stat)] = Rating(editor.TotalRating(stat));
        return stats;
    }

    public static IReadOnlyList<ChangeSource>? ChangedBy(CharacterBuild build)
    {
        var sources = build.Talents.Order().Select(id => new ChangeSource(EntityType.Talent, id))
            .Concat(build.LegendaryItemIds.Select(item => Catalog.CreateLegendary(build.Hero, item)?.LegendaryPowerId).OfType<int>().Distinct()
                .Select(id => new ChangeSource(EntityType.LegendaryPower, id)))
            .ToList();
        return sources.Count == 0 ? null : sources;
    }

    private static string AttributeName(RatedStat stat) => stat switch
    {
        RatedStat.Crit => AttributeNames.CriticalStrike,
        RatedStat.Haste => AttributeNames.Haste,
        RatedStat.Expertise => AttributeNames.Expertise,
        _ => AttributeNames.Spirit,
    };

    private static StatRolls Rating(double value) => new() { Rating = [(decimal)Math.Round(value)] };
}
