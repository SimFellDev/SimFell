namespace FellowshipSim.Core.APL;

public static class DefaultActionLists
{
    public const string DefaultName = "Default";

    private const string Prefix = "FellowshipSim.Core.Heroes.";
    private const string Folder = ".ActionLists.";
    private const string Extension = ".simc";

    private static readonly Dictionary<(string Hero, string Name), string> Resources = typeof(DefaultActionLists).Assembly
        .GetManifestResourceNames()
        .Where(r => r.StartsWith(Prefix, StringComparison.Ordinal) && r.EndsWith(Extension, StringComparison.Ordinal) && r.Contains(Folder))
        .ToDictionary(r =>
        {
            string rest = r[Prefix.Length..^Extension.Length];
            int folder = rest.IndexOf(Folder, StringComparison.Ordinal);
            return (rest[..folder], rest[(folder + Folder.Length)..]);
        }, r => r, new KeyComparer());

    public static IReadOnlyList<string> Names(string hero) => Resources.Keys
        .Where(k => k.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase))
        .Select(k => k.Name)
        .OrderBy(n => n == DefaultName ? 0 : 1).ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static string? Read(string hero, string name)
    {
        if (!Resources.TryGetValue((hero, name), out var resource)) return null;
        using var stream = typeof(DefaultActionLists).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed class KeyComparer : IEqualityComparer<(string Hero, string Name)>
    {
        public bool Equals((string Hero, string Name) a, (string Hero, string Name) b) =>
            a.Hero.Equals(b.Hero, StringComparison.OrdinalIgnoreCase) && a.Name.Equals(b.Name, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Hero, string Name) key) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(key.Hero), StringComparer.OrdinalIgnoreCase.GetHashCode(key.Name));
    }
}
