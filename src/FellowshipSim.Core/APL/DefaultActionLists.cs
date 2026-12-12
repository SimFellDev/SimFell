namespace FellowshipSim.Core.APL;

public static class DefaultActionLists
{
    public const string DefaultName = "Default";

    private const string Prefix = "FellowshipSim.Core.Heroes.";
    private const string Folder = ".ActionLists.";
    private const string Extension = ".simc";

    private readonly record struct ListKey(string Hero, string Name);

    private static readonly Dictionary<ListKey, string> Resources = typeof(DefaultActionLists).Assembly
        .GetManifestResourceNames()
        .Where(r => r.StartsWith(Prefix, StringComparison.Ordinal) && r.EndsWith(Extension, StringComparison.Ordinal) && r.Contains(Folder))
        .ToDictionary(r =>
        {
            var rest = r[Prefix.Length..^Extension.Length];
            var folder = rest.IndexOf(Folder, StringComparison.Ordinal);
            return new ListKey(rest[..folder], rest[(folder + Folder.Length)..]);
        }, r => r, new KeyComparer());

    public static IReadOnlyList<string> Names(string hero) => Resources.Keys
        .Where(k => k.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase))
        .Select(k => k.Name)
        .OrderBy(n => n == DefaultName ? 0 : 1).ThenBy(n => n, StringComparer.OrdinalIgnoreCase)
        .ToList();

    public static string? Read(string hero, string name)
    {
        if (!Resources.TryGetValue(new ListKey(hero, name), out var resource)) return null;
        using var stream = typeof(DefaultActionLists).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private sealed class KeyComparer : IEqualityComparer<ListKey>
    {
        public bool Equals(ListKey first, ListKey second) =>
            first.Hero.Equals(second.Hero, StringComparison.OrdinalIgnoreCase) && first.Name.Equals(second.Name, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode(ListKey key) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(key.Hero), StringComparer.OrdinalIgnoreCase.GetHashCode(key.Name));
    }
}
