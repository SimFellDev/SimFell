using System.Text.Json;
using Microsoft.CodeAnalysis.Text;

namespace FellowshipSim.Codex.Generators;

internal static class HeroSegments
{
    private const string HeroTypeText = "\"$type\":\"hero\"";
    private const string TuningObjectText = "\"tuning\":{";
    private const string TuningProperty = "tuning";
    private const string HeroesProperty = "heroes";
    private const string OriginsProperty = "origins";
    private const string TypeProperty = "type";
    private const string NameProperty = "name";
    private const string PortraitProperty = "portrait";
    private const string HeroOriginType = "hero";

    private readonly record struct PortraitPart(string Part, string Hero);

    public static EquatableArray<HeroSegment> Of(SourceText? entities, CancellationToken ct)
    {
        var portraits = new Dictionary<string, string>(StringComparer.Ordinal);
        var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        if (entities == null) return new([]);
        foreach (var line in entities.Lines)
        {
            ct.ThrowIfCancellationRequested();
            var text = line.ToString();
            var hero = text.Contains(HeroTypeText);
            if (!hero && !text.Contains(TuningObjectText)) continue;
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(text);
            }
            catch (JsonException)
            {
                continue;
            }
            using (document)
            {
                var root = document.RootElement;
                if (hero && String(root, NameProperty) is { Length: > 0 } name && String(root, PortraitProperty) is { Length: > 0 } portrait)
                {
                    portraits[name] = portrait;
                }
                if (!root.TryGetProperty(TuningProperty, out var tuning) || tuning.ValueKind != JsonValueKind.Object) continue;
                var heroes = HeroesOf(root);
                if (heroes.Count == 0) continue;
                foreach (var key in tuning.EnumerateObject())
                {
                    var dot = key.Name.IndexOf('.');
                    if (dot <= 0) continue;
                    var segment = key.Name.Substring(0, dot);
                    if (!counts.TryGetValue(segment, out var byHero)) counts[segment] = byHero = new Dictionary<string, int>(StringComparer.Ordinal);
                    foreach (var heroName in heroes) byHero[heroName] = byHero.TryGetValue(heroName, out var count) ? count + 1 : 1;
                }
            }
        }

        var parts = portraits
            .SelectMany(p => p.Value.Split('_').Distinct(StringComparer.OrdinalIgnoreCase).Select(part => new PortraitPart(part, p.Key)))
            .GroupBy(p => p.Part, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single().Hero, StringComparer.OrdinalIgnoreCase);
        var segments = portraits.Keys.Select(h => new HeroSegment(h, h)).ToList();
        foreach (var (segment, byHero) in counts)
        {
            if (portraits.ContainsKey(segment) || !parts.TryGetValue(segment, out var portraitHero)) continue;
            var most = byHero.OrderByDescending(c => c.Value).ThenBy(c => c.Key, StringComparer.Ordinal).First().Key;
            if (most == portraitHero) segments.Add(new HeroSegment(segment, most));
        }
        return new([.. segments.OrderBy(s => s.Segment, StringComparer.Ordinal)]);
    }

    private static HashSet<string> HeroesOf(JsonElement record)
    {
        var heroes = new HashSet<string>(StringComparer.Ordinal);
        if (record.TryGetProperty(HeroesProperty, out var list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (var hero in list.EnumerateArray())
            {
                if (hero.ValueKind == JsonValueKind.String && hero.GetString() is { Length: > 0 } name) heroes.Add(name);
            }
        }
        if (record.TryGetProperty(OriginsProperty, out var origins) && origins.ValueKind == JsonValueKind.Array)
        {
            foreach (var origin in origins.EnumerateArray())
            {
                if (origin.ValueKind == JsonValueKind.Object && String(origin, TypeProperty) == HeroOriginType && String(origin, NameProperty) is { Length: > 0 } name) heroes.Add(name);
            }
        }
        return heroes;
    }

    private static string? String(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
}
