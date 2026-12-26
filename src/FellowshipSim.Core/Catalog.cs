using FellowshipSim.Core.Customization.Augmentations;
using FellowshipSim.Core.Customization.Glyphs;
using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Customization.RelicPassives;
using FellowshipSim.Core.Customization.Weapons;
using FellowshipSim.Core.Dungeons.Affixes;

namespace FellowshipSim.Core;

public static partial class Catalog
{
    private readonly record struct TalentClass(Type Type, Func<Talent> New);

    private readonly record struct AugmentationClass(int Id, Type Type, Func<int, Augmentation> New);

    private readonly record struct GlyphClass(int Id, string Name, Type Type, Func<int, Glyph> New);

    private readonly record struct WeaponClass(int Id, Type Type, Func<Weapon> New);

    private readonly record struct RelicPassiveClass(int Id, Type Type, Func<RelicPassive> New);

    private readonly record struct LegendaryClass(string Hero, Type Type, Func<Legendary> New, IReadOnlyList<int> ItemIds);

    private readonly record struct LegendaryKey(string Hero, int ItemId);

    public static IReadOnlyDictionary<string, Type> Heroes { get; } = HeroClasses.ToDictionary(h => h.Name, h => h.Type, StringComparer.OrdinalIgnoreCase);

    public static bool HasHero(string name) => Heroes.ContainsKey(name);

    public static IReadOnlyList<DungeonAffix> DungeonAffixes { get; } = DungeonAffixConstructors.Select(c => c()).OrderBy(a => a.Id).ToList();

    public static Hero CreateHero(string name) =>
        NewHero(name) ?? throw new NotSupportedException($"{name} is not supported yet (supported: {string.Join(", ", Heroes.Keys)}).");

    private static readonly Dictionary<int, Func<Talent>> TalentsById = TalentsByIdOf();

    private static Dictionary<int, Func<Talent>> TalentsByIdOf()
    {
        var byId = new Dictionary<int, TalentClass>();
        foreach (var create in TalentConstructors)
        {
            var talent = create();
            if (talent.Id == 0) continue;
            if (byId.TryGetValue(talent.Id, out var other))
            {
                throw new InvalidOperationException($"{talent.GetType().Name} and {other.Type.Name} share the talent ID {talent.Id}.");
            }
            byId[talent.Id] = new(talent.GetType(), create);
        }
        return byId.ToDictionary(e => e.Key, e => e.Value.New);
    }

    public static Talent? CreateTalent(int id) => TalentsById.TryGetValue(id, out var create) ? create() : null;

    private static readonly AugmentationClass[] AugmentationClasses = AugmentationClassesOf();

    private static AugmentationClass[] AugmentationClassesOf()
    {
        var classes = new List<AugmentationClass>();
        foreach (var create in AugmentationConstructors)
        {
            var augmentation = create(1);
            if (augmentation.Id == 0) continue;
            if (classes.FirstOrDefault(c => c.Id == augmentation.Id) is { Type: { } other })
            {
                throw new InvalidOperationException($"{augmentation.GetType().Name} and {other.Name} share the augmentation ID {augmentation.Id}.");
            }
            classes.Add(new(augmentation.Id, augmentation.GetType(), create));
        }
        return [.. classes];
    }

    private static readonly Dictionary<int, Func<int, Augmentation>> AugmentationsById = AugmentationClasses.ToDictionary(a => a.Id, a => a.New);

    public static Augmentation? CreateAugmentation(int id, int rank) => AugmentationsById.TryGetValue(id, out var create) ? create(rank) : null;

    private static readonly GlyphClass[] GlyphClasses = GlyphClassesOf();

    private static GlyphClass[] GlyphClassesOf()
    {
        var classes = new List<GlyphClass>();
        foreach (var create in GlyphConstructors)
        {
            var glyph = create(1);
            if (glyph.Id == 0) continue;
            if (classes.FirstOrDefault(c => c.Id == glyph.Id) is { Type: { } other })
            {
                throw new InvalidOperationException($"{glyph.GetType().Name} and {other.Name} share the glyph ID {glyph.Id}.");
            }
            classes.Add(new(glyph.Id, glyph.Name, glyph.GetType(), create));
        }
        return [.. classes];
    }

    private static readonly Dictionary<int, Func<int, Glyph>> GlyphsById = GlyphClasses.ToDictionary(g => g.Id, g => g.New);

    private static readonly Dictionary<string, int> GlyphIdsByName = GlyphClasses.ToDictionary(g => g.Name, g => g.Id, StringComparer.OrdinalIgnoreCase);

    public static Glyph? CreateGlyph(int id, int rank) => GlyphsById.TryGetValue(id, out var create) ? create(rank) : null;

    private static readonly WeaponClass[] WeaponClasses = WeaponClassesOf();

    private static WeaponClass[] WeaponClassesOf()
    {
        var classes = new List<WeaponClass>();
        foreach (var create in WeaponConstructors)
        {
            var weapon = create();
            if (weapon.WeaponAbilityId == 0) continue;
            if (classes.FirstOrDefault(c => c.Id == weapon.WeaponAbilityId) is { Type: { } other })
            {
                throw new InvalidOperationException($"{weapon.GetType().Name} and {other.Name} share the weapon ability ID {weapon.WeaponAbilityId}.");
            }
            classes.Add(new(weapon.WeaponAbilityId, weapon.GetType(), create));
        }
        return [.. classes];
    }

    private static readonly Dictionary<int, Func<Weapon>> WeaponsById = WeaponClasses.ToDictionary(w => w.Id, w => w.New);

    public static Weapon? CreateWeapon(int weaponAbilityId) => WeaponsById.TryGetValue(weaponAbilityId, out var create) ? create() : null;

    private static readonly RelicPassiveClass[] RelicPassiveClasses = RelicPassiveClassesOf();

    private static RelicPassiveClass[] RelicPassiveClassesOf()
    {
        var classes = new List<RelicPassiveClass>();
        foreach (var create in RelicPassiveConstructors)
        {
            var relicPassive = create();
            if (relicPassive.Id == 0) continue;
            if (classes.FirstOrDefault(c => c.Id == relicPassive.Id) is { Type: { } other })
            {
                throw new InvalidOperationException($"{relicPassive.GetType().Name} and {other.Name} share the relic passive ID {relicPassive.Id}.");
            }
            classes.Add(new(relicPassive.Id, relicPassive.GetType(), create));
        }
        return [.. classes];
    }

    private static readonly Dictionary<int, Func<RelicPassive>> RelicPassivesById = RelicPassiveClasses.ToDictionary(r => r.Id, r => r.New);

    public static RelicPassive? CreateRelicPassive(int id) => RelicPassivesById.TryGetValue(id, out var create) ? create() : null;

    public static RelicPassive? RelicPassiveOfItem(int itemId) => AllRelicPassives.FirstOrDefault(r => r.Items.Any(i => i.Id == itemId));

    public static RelicItem? RelicItemOf(int itemId) => AllRelicItems.FirstOrDefault(i => i.Id == itemId);

    public static IEnumerable<RelicItem> AllRelicItems => AllRelicPassives.SelectMany(r => r.Items);

    public static int GlyphIdByName(string name) => GlyphIdsByName.TryGetValue(name, out var id) ? id : 0;

    private static readonly LegendaryClass[] LegendaryClasses =
    [
        .. LegendaryConstructors.Select(create =>
        {
            var legendary = create();
            return new LegendaryClass(legendary.HeroName.ToLowerInvariant(), legendary.GetType(), create, legendary.ItemIds);
        }),
    ];

    private static readonly Dictionary<LegendaryKey, Func<Legendary>> LegendariesByItem = ByItem(LegendaryClasses);

    private static Dictionary<LegendaryKey, Func<Legendary>> ByItem(LegendaryClass[] legendaries)
    {
        var byItem = new Dictionary<LegendaryKey, Func<Legendary>>();
        foreach (var legendary in legendaries)
        {
            foreach (var itemId in legendary.ItemIds) byItem.Add(new LegendaryKey(legendary.Hero, itemId), legendary.New);
        }
        return byItem;
    }

    public static Legendary? CreateLegendary(string hero, int itemId) =>
        LegendariesByItem.TryGetValue(new(hero.ToLowerInvariant(), itemId), out var create) ? create() : null;

    public static IEnumerable<Legendary> Legendaries(string hero) =>
        LegendaryClasses.Where(l => l.Hero == hero.ToLowerInvariant()).Select(l => l.New());

    public static IEnumerable<Talent> AllTalents => TalentsById.Values.Select(create => create()).ToArray();

    public static IEnumerable<Legendary> AllLegendaries => LegendaryClasses.Select(l => l.New()).ToArray();

    public static IEnumerable<Augmentation> AllAugmentations => AugmentationClasses.Select(a => a.New(1)).ToArray();

    public static IEnumerable<Glyph> AllGlyphs => GlyphClasses.Select(g => g.New(1)).ToArray();

    public static IEnumerable<Weapon> AllWeapons => WeaponClasses.Select(w => w.New()).ToArray();

    public static IEnumerable<RelicPassive> AllRelicPassives => RelicPassiveClasses.Select(r => r.New()).ToArray();

    public static IEnumerable<Type> GearTypes(string hero) =>
        AugmentationClasses.Select(a => a.Type).Concat(GlyphClasses.Select(g => g.Type)).Concat(WeaponClasses.Select(w => w.Type)).Concat(RelicPassiveClasses.Select(r => r.Type))
            .Concat(LegendaryClasses.Where(l => l.Hero == hero.ToLowerInvariant()).Select(l => l.Type))
            .Distinct();
}
