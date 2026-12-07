namespace FellowshipSim.Core.Import;

public static class BalanceProfiles
{
    public const string ProfileName = "Balance";

    private const string Prefix = "FellowshipSim.Core.Heroes.";
    private const string Suffix = ".Profiles." + ProfileName + ".simc";

    private static readonly Dictionary<string, string> Resources = typeof(BalanceProfiles).Assembly
        .GetManifestResourceNames()
        .Where(r => r.StartsWith(Prefix, StringComparison.Ordinal) && r.EndsWith(Suffix, StringComparison.Ordinal))
        .ToDictionary(r => r[Prefix.Length..^Suffix.Length], r => r, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<string> Heroes { get; } = Resources.Keys.Order(StringComparer.OrdinalIgnoreCase).ToList();

    public static string? Read(string hero)
    {
        if (!Resources.TryGetValue(hero, out var resource)) return null;
        using var stream = typeof(BalanceProfiles).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
