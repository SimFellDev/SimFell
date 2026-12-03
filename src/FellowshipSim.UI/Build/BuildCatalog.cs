using System.Collections.Concurrent;
using FellowshipSim.Core;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Augmentations;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Customization.StatEnchants;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;

namespace FellowshipSim.UI.Build;

public sealed class BuildCatalog
{
    public const int DefaultMaxRank = 4;

    public static readonly int[] LegendarySlotOrder = [5899, 5898, 5900];

    private static readonly ConcurrentDictionary<string, BuildCatalog> Heroes = new(StringComparer.OrdinalIgnoreCase);

    private BuildCatalog(string hero)
    {
        Hero = hero;
        var heroClass = BuildHeroes.Create(hero);
        Talents = heroClass.TalentTreeSlots
            .Select(slot => new TalentOption(slot, Catalog.CreateTalent(slot.TalentId) is { } talent
                ? new BuildOption(talent.Id, talent.Name,
                    talent.Icon ?? GameIcons.Talents.GetValueOrDefault(talent.Id) ?? GameIcons.Names.GetValueOrDefault(talent.Name))
                : new BuildOption(slot.TalentId, GameHeroData.TalentNames.GetValueOrDefault(slot.TalentId, $"Talent {slot.TalentId}"),
                    GameIcons.Talents.GetValueOrDefault(slot.TalentId), Modeled: false)))
            .ToList();
        var weapons = heroClass.WeaponNames;
        Weapons = weapons
            .Select(w => (Id: w.Key, Name: weapons.Values.Count(n => n == w.Value) == 1
                ? w.Value
                : Catalog.CreateWeapon(w.Key)?.Name ?? GameHeroData.WeaponAbilityNames.GetValueOrDefault(w.Key, w.Value)))
            .Select(w => (w.Id, w.Name, Engine: Catalog.CreateWeapon(w.Id)))
            .Select(w => new BuildOption(w.Id, w.Name, w.Engine?.Icon ?? GameIcons.WeaponAbilities.GetValueOrDefault(w.Id), Modeled: w.Engine != null))
            .OrderBy(o => o.Name).ToList();
        var gameLegendaries = GameHeroData.Legendaries.GetValueOrDefault(hero) ?? new Dictionary<int, string>();
        var engineLegendaries = Catalog.Legendaries(hero).Where(l => l.ItemIds.Count > 0).ToList();
        var legendaries = gameLegendaries.Select(l => (Item: l.Key, Name: l.Value, Engine: Catalog.CreateLegendary(hero, l.Key)))
            .Concat(engineLegendaries.Where(e => !e.ItemIds.Any(gameLegendaries.ContainsKey)).Select(e => (Item: e.ItemIds[0], e.Name, Engine: (Legendary?)e)))
            .ToList();
        Legendaries = legendaries
            .Select(l => new BuildOption(l.Item, l.Engine?.Name ?? l.Name,
                l.Engine?.Icon ?? GameIcons.LegendaryItems.GetValueOrDefault($"{hero}:{l.Item}"),
                l.Engine?.IsModeled == true))
            .OrderBy(o => Array.IndexOf(LegendarySlotOrder, o.Id) is >= 0 and var slot ? slot : LegendarySlotOrder.Length)
            .ThenBy(o => o.Name).ToList();
        _legendaryOfItem = legendaries.SelectMany(l => (l.Engine?.ItemIds ?? []).Append(l.Item).Select(id => (Item: id, Option: l.Item)))
            .DistinctBy(x => x.Item).ToDictionary(x => x.Item, x => x.Option);
        Relics = Catalog.AllRelicPassives
            .SelectMany(r => r.Items.Select(i => new RelicOption(i.Id, i.Name, r.Name, i.Icon)))
            .OrderBy(o => o.Name).ToList();
        var augmentations = Catalog.AllAugmentations.ToList();
        List<BuildOption> OfKind<T>() => augmentations.OfType<T>().Cast<Augmentation>()
            .Select(t => new BuildOption(t.Id, t.Name, t.Icon ?? GameIcons.Augmentations.GetValueOrDefault(t.Id), MaxRank: GameIcons.AugmentationMaxRanks.GetValueOrDefault(t.Id, DefaultMaxRank)))
            .OrderBy(o => o.Name).ToList();
        Aspects = OfKind<Aspect>();
        Sigils = OfKind<Sigil>();
        ProtectiveEnchants = OfKind<ProtectiveEnchant>();
        var mainStat = heroClass.MainStat;
        MainStatShort = mainStat switch { MainStat.Strength => "Str", MainStat.Agility => "Agi", _ => "Int" };
        StatEnchants = StatEnchant.All
            .Select(e => new StatEnchantOption(e, e.NameFor(mainStat)))
            .ToList();
        Glyphs = Catalog.AllGlyphs
            .Select(b => new BuildOption(b.Id, b.Name, b.Icon ?? GameIcons.Glyphs.GetValueOrDefault(b.Id), MaxRank: GameIcons.GlyphMaxRanks.GetValueOrDefault(b.Id, DefaultMaxRank)))
            .OrderBy(o => o.Name).ToList();
    }

    public static BuildCatalog For(string hero) => Heroes.GetOrAdd(hero, h => new BuildCatalog(h));

    public string Hero { get; }

    public string MainStatShort { get; }

    public IReadOnlyList<TalentOption> Talents { get; }

    public IReadOnlyList<BuildOption> Weapons { get; }

    public IReadOnlyList<BuildOption> Legendaries { get; }

    private readonly Dictionary<int, int> _legendaryOfItem;

    public int? LegendaryOption(int? itemId) => itemId is { } id && _legendaryOfItem.TryGetValue(id, out int option) ? option : null;

    public IReadOnlyList<RelicOption> Relics { get; }

    public IReadOnlyList<BuildOption> Aspects { get; }

    public IReadOnlyList<BuildOption> Sigils { get; }

    public IReadOnlyList<BuildOption> ProtectiveEnchants { get; }

    public IReadOnlyList<StatEnchantOption> StatEnchants { get; }

    public IReadOnlyList<BuildOption> Glyphs { get; }

    public static IReadOnlyList<GemColor> GemColors { get; } = Enum.GetValues<GemColor>();

    public static string? GemIconUrl(GemColor color) => GameIcons.Gems.GetValueOrDefault(color.ToString());

    private static readonly ConcurrentDictionary<int, string?> LogIdIcons = new();

    public static string? IconUrl(int logId, string name) =>
        LogIdIcons.GetOrAdd(logId, IconOfLogId) ?? GameIcons.Names.GetValueOrDefault(name);

    private static string? IconOfLogId(int logId) => logId switch
    {
        >= LogIds.AugmentationOffset => Catalog.CreateAugmentation(logId - LogIds.AugmentationOffset, 1)?.Icon
                                        ?? GameIcons.Augmentations.GetValueOrDefault(logId - LogIds.AugmentationOffset),
        >= LogIds.TalentOffset => Catalog.CreateTalent(logId - LogIds.TalentOffset)?.Icon ?? GameIcons.Talents.GetValueOrDefault(logId - LogIds.TalentOffset),
        >= LogIds.EffectOffset => GameIcons.Effects.GetValueOrDefault(logId - LogIds.EffectOffset),
        > 0 => GameIcons.Abilities.GetValueOrDefault(logId),
        _ => null,
    };

    public static string? GemIconUrl(GemItem gem) => GameIcons.GemItems.GetValueOrDefault(gem.Id);

    public static IReadOnlyList<string> GameHeroes { get; } = GameIcons.Heroes.Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? PortraitUrl(string hero) => GameIcons.Heroes.GetValueOrDefault(hero);

    public int PointsLeft(IEnumerable<int> talents)
    {
        var picked = talents.ToHashSet();
        return FellowshipSim.Core.Domain.Hero.TalentPoints - Talents.Where(t => picked.Contains(t.Slot.TalentId)).Sum(t => t.Slot.Cost);
    }
}
