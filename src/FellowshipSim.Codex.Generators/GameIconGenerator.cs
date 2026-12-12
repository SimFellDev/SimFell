using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Fellowship.SDK;
using Fellowship.SDK.Documents;
using Fellowship.SDK.Models;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FellowshipSim.Codex.Generators;

[Generator(LanguageNames.CSharp)]
public sealed class GameIconGenerator : IIncrementalGenerator
{
    private static readonly EntityType[] NameTypes =
    [
        EntityType.Ability, EntityType.Effect, EntityType.Talent, EntityType.Aspect, EntityType.Sigil, EntityType.ProtectiveEnchant,
        EntityType.Glyph, EntityType.WeaponPower, EntityType.LegendaryPower,
    ];

    private static readonly IReadOnlyDictionary<EntityType, Func<EntityDocument, IconRank>> Types =
        new Dictionary<EntityType, Func<EntityDocument, IconRank>>
        {
            [EntityType.Ability] = d => new IconRank(((AbilityDocument)d).Icon, 0),
            [EntityType.Effect] = d => new IconRank(((EffectDocument)d).Icon, 0),
            [EntityType.Talent] = d => new IconRank(((TalentDocument)d).Icon, 0),
            [EntityType.Aspect] = d => new IconRank(((AugmentationDocument)d).Icon, ((AugmentationDocument)d).MaxRank ?? 0),
            [EntityType.Sigil] = d => new IconRank(((AugmentationDocument)d).Icon, ((AugmentationDocument)d).MaxRank ?? 0),
            [EntityType.ProtectiveEnchant] = d => new IconRank(((AugmentationDocument)d).Icon, ((AugmentationDocument)d).MaxRank ?? 0),
            [EntityType.Enchant] = d => new IconRank(((AugmentationDocument)d).Icon, 0),
            [EntityType.Glyph] = d => new IconRank(((GlyphDocument)d).Icon, ((GlyphDocument)d).MaxRank ?? 0),
            [EntityType.WeaponPower] = d => new IconRank(((WeaponPowerDocument)d).Icon, 0),
            [EntityType.LegendaryPower] = d => new IconRank(((LegendaryPowerDocument)d).Icon, 0),
            [EntityType.Gem] = d => new IconRank(((GemDocument)d).Icon, 0),
            [EntityType.Hero] = d => new IconRank(((HeroDocument)d).Portrait, 0),
        };

    private static readonly string[] Markers = [.. Types.Keys.Select(t => $"\"{EntityDocuments.Discriminator}\":\"{EntityTypes.Slug(t)}\"")];

    private sealed record Record(EntityType Type, int Id, string Name, string Icon, bool Weapon, EquatableArray<string> Heroes, int MaxRank);

    private sealed record Export(EquatableArray<GameTable> Tables, string? BuildDate);

    private readonly record struct IconRank(string? Icon, int MaxRank);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var export = context.AdditionalTextsProvider
            .Where(f => Path.GetFileName(f.Path) is ExportFiles.Entities or ExportFiles.Settings)
            .Collect()
            .Select((all, ct) => Read(all, ct));
        context.RegisterSourceOutput(export, (spc, e) =>
        {
            if (e == null) return;
            spc.AddSource("GameIcons.g.cs", SourceText.From(GameTables.Write("GameIcons", e.Tables, e.BuildDate), Encoding.UTF8));
        });
    }

    private static Export? Read(ImmutableArray<AdditionalText> files, CancellationToken ct)
    {
        var entities = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Entities)?.GetText(ct);
        var settings = files.FirstOrDefault(f => Path.GetFileName(f.Path) == ExportFiles.Settings)?.GetText(ct);
        if (entities == null) return null;

        string? buildDate = null;
        if (settings != null)
        {
            var file = JsonSerializer.Deserialize<SettingsFile>(settings.ToString(), EntityDocuments.Options);
            buildDate = file?.BuildDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        var records = new List<Record>();
        foreach (var line in entities.Lines)
        {
            ct.ThrowIfCancellationRequested();
            var text = line.ToString();
            if (!Markers.Any(text.Contains)) continue;
            EntityDocument? document;
            try
            {
                document = JsonSerializer.Deserialize<EntityDocument>(text, EntityDocuments.Options);
            }
            catch (JsonException)
            {
                continue;
            }
            if (RecordOf(document) is { } record) records.Add(record);
        }

        var byId = records.OrderBy(r => r.Id).ToList();
        IEnumerable<Record> Of(EntityType type) => byId.Where(r => r.Type == type);
        IEnumerable<Record> WithIcon(EntityType type) => Of(type).Where(r => r.Icon.Length > 0);
        GameTable ById(string name, IEnumerable<Record> rows) =>
            new(name, CSharpTypes.Int, CSharpTypes.String, false, new([.. rows.Select(r => new TableEntry(Int(r.Id), Url(r.Icon)))]));

        var colours = new List<TableEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var gem in WithIcon(EntityType.Gem))
        {
            var colour = gem.Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
            if (colour.Length > 0 && seen.Add(colour)) colours.Add(new TableEntry(GameTables.Literal(colour), Url(gem.Icon)));
        }

        var tables = new List<GameTable>
        {
            ById("Abilities", WithIcon(EntityType.Ability)),
            ById("Effects", WithIcon(EntityType.Effect)),
            new("Names", CSharpTypes.String, CSharpTypes.String, true,
                new([.. NameTypes.SelectMany(WithIcon)
                    .Where(r => r.Name.Trim().Length > 0)
                    .GroupBy(r => r.Name.ToLowerInvariant()).Select(g => g.First())
                    .OrderBy(r => r.Name, StringComparer.Ordinal)
                    .Select(r => new TableEntry(GameTables.Literal(r.Name), Url(r.Icon)))])),
            ById("StatEnchants", WithIcon(EntityType.Enchant)),
            ById("GemItems", WithIcon(EntityType.Gem)),
            new("Gems", CSharpTypes.String, CSharpTypes.String, false,
                new([.. colours.OrderBy(c => c.Key, StringComparer.Ordinal)])),
            new("Heroes", CSharpTypes.String, CSharpTypes.String, true,
                new([.. WithIcon(EntityType.Hero).OrderBy(r => r.Name, StringComparer.Ordinal).Select(r => new TableEntry(GameTables.Literal(r.Name), Url(r.Icon)))])),
            new("WeaponHeroes", CSharpTypes.Int, "string[]", false,
                new([.. Of(EntityType.Ability).Where(r => r.Weapon)
                    .Select(r => new TableEntry(Int(r.Id), "[" + string.Join(", ", r.Heroes.Select(GameTables.Literal)) + "]"))])),
            new("AugmentationMaxRanks", CSharpTypes.Int, CSharpTypes.Int, false,
                new([.. new[] { EntityType.Aspect, EntityType.Sigil, EntityType.ProtectiveEnchant }.SelectMany(Of).OrderBy(r => r.Id)
                    .Where(r => r.MaxRank != 0).Select(r => new TableEntry(Int(r.Id), Int(r.MaxRank)))])),
            new("GlyphMaxRanks", CSharpTypes.Int, CSharpTypes.Int, false,
                new([.. Of(EntityType.Glyph).Where(r => r.MaxRank != 0).Select(r => new TableEntry(Int(r.Id), Int(r.MaxRank)))])),
        };
        return new Export(new([.. tables]), buildDate);
    }

    private static Record? RecordOf(EntityDocument? document)
    {
        if (document == null || !Types.TryGetValue(EntityTypes.TypeOf(document), out var read)) return null;
        var (icon, maxRank) = read(document);
        var ability = document as AbilityDocument;
        return new Record(EntityTypes.TypeOf(document), document.Id, document.Name ?? "", icon ?? "", ability?.Category == AbilityCategory.Weapon,
            new([.. (ability?.Heroes ?? []).Select(h => h.ToString())]), maxRank);
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Url(string texture) => GameTables.Literal(Textures.Url(texture));
}
