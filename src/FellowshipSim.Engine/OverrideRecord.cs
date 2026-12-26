using FellowshipSim.Core;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Aspects;
using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Customization.Sigils;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Engine;

internal sealed record OverrideRecord(OverrideKind Kind, Type Type, string Slug, string Name, IReadOnlyList<TunedValue> Values,
    GemNode? Node = null)
{
    private readonly record struct RecordKey(OverrideKind Kind, Type Type, GemNode? Node = null);

    private readonly record struct GameName(RecordKey Key, string Name);

    public static IReadOnlyList<OverrideRecord> All { get; } = AllOf(OverrideValues.All);

    public bool IsNamed(string record) => AplNames.SameName(record, Slug) || Node == null && AplNames.SameName(record, Type.Name) || AplNames.SameName(record, Name);

    public bool IsIn(Tunings tunings) => Node == null ? tunings.HasRecord(Type) : tunings.HasGemNode(Node);

    private static IReadOnlyList<OverrideRecord> AllOf(IReadOnlyList<TunedValue> values)
    {
        var names = GameNames().ToDictionary(found => found.Key, found => found.Name);
        var tuned = values.ToLookup(value => new RecordKey(value.Kind, value.Record, value.Node));
        var records = new List<OverrideRecord>();
        foreach (var key in tuned.Select(rows => rows.Key).Union(names.Keys))
        {
            IReadOnlyList<TunedValue> rows = [.. tuned[key]];
            var written = rows.Select(row => row.RecordName).FirstOrDefault(name => name != null);
            var slug = AplNames.Slug(written ?? EngineOverrideLine.Words(key.Type.Name));
            records.Add(new OverrideRecord(key.Kind, key.Type, slug, names.GetValueOrDefault(key) ?? written ?? EngineOverrideLine.Words(key.Type.Name), rows, key.Node));
        }
        return records;
    }

    private static IEnumerable<GameName> GameNames()
    {
        static GameName Of(OverrideKind kind, object record, string name) => new(new RecordKey(kind, record.GetType()), name);

        foreach (var (name, type) in Catalog.Heroes) yield return new GameName(new RecordKey(OverrideKind.Hero, type), name);
        foreach (var talent in Catalog.AllTalents) yield return Of(OverrideKind.Talent, talent, talent.Name);
        foreach (var augmentation in Catalog.AllAugmentations)
        {
            OverrideKind? kind = augmentation switch
            {
                Aspect => OverrideKind.Aspect,
                Sigil => OverrideKind.Sigil,
                ProtectiveEnchant => OverrideKind.ProtectiveEnchant,
                _ => null,
            };
            if (kind is { } found) yield return Of(found, augmentation, augmentation.Name);
        }
        foreach (var glyph in Catalog.AllGlyphs) yield return Of(OverrideKind.Glyph, glyph, glyph.Name);
        foreach (var relic in Catalog.AllRelicPassives) yield return Of(OverrideKind.Relic, relic, relic.Name);
        foreach (var weapon in Catalog.AllWeapons) yield return Of(OverrideKind.Weapon, weapon, weapon.Name);
        foreach (var legendary in Catalog.AllLegendaries) yield return Of(OverrideKind.Legendary, legendary, legendary.Name);
        foreach (var gem in Enum.GetValues<GemColor>().Select(Gem.Create))
        {
            foreach (var node in gem.Tree) yield return new GameName(new RecordKey(OverrideKind.Gem, gem.GetType(), node), node.Name);
        }
    }
}
