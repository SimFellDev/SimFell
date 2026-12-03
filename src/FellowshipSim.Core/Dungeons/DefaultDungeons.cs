namespace FellowshipSim.Core.Dungeons;

public static class DefaultDungeons
{
    public const string DefaultName = "Default";

    private const string Prefix = "FellowshipSim.Core.Dungeons.";
    private const string Extension = ".simc";

    private static readonly Dictionary<string, string> Resources = typeof(DefaultDungeons).Assembly
        .GetManifestResourceNames()
        .Where(r => r.StartsWith(Prefix, StringComparison.Ordinal) && r.EndsWith(Extension, StringComparison.Ordinal))
        .ToDictionary(r => r[Prefix.Length..^Extension.Length], r => r, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Names { get; } = Resources.Keys
        .OrderBy(n => n == DefaultName ? 0 : 1).ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static string? Read(string name)
    {
        if (!Resources.TryGetValue(name, out var resource)) return null;
        using var stream = typeof(DefaultDungeons).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static DungeonProfile Default => DungeonProfile.Parse(Read(DefaultName)!);
}
