using System.Text.RegularExpressions;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed record ActionListEntry(string Hero, string Name, bool Shared = false, bool BuiltIn = false);

public sealed partial class ActionListStore(ReplayLibrary library, IBlobStore store)
{
    private const string FileExtension = ".simc";
    private const string FileSearchPattern = "*" + FileExtension;
    private const int MostNameLength = 64;

    public string SharedDirectory => Path.Combine(library.DataDirectory, DataFolderNames.ActionListsFolder);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 _-]{0,63}$")]
    private static partial Regex NamePattern();

    public static bool IsValidName(string name) => NamePattern().IsMatch(name);

    public static bool IsStoredName(string name) => DiskBlobStore.IsSegment($"{name}{FileExtension}");

    public static string ValidName(string name, string fallback)
    {
        var valid = new string(name.Where(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '_' or '-').ToArray()).Trim(' ', '_', '-');
        valid = valid.Length > MostNameLength ? valid[..MostNameLength].TrimEnd() : valid;
        return IsValidName(valid) ? valid : fallback;
    }

    public async Task<IReadOnlyList<ActionListEntry>> ListAsync(Visitor visitor, IEnumerable<string> heroes, CancellationToken ct = default)
    {
        var entries = new List<ActionListEntry>();
        foreach (var hero in heroes)
        {
            var prefix = visitor.Key($"{DataFolderNames.ActionListsFolder}/{hero}");
            entries.AddRange((await store.ListAsync(prefix, ct))
                .Where(key => key.EndsWith(FileExtension, StringComparison.Ordinal) && key.LastIndexOf('/') == prefix.Length)
                .Select(key => new ActionListEntry(hero, key[(prefix.Length + 1)..^FileExtension.Length])));
            var shared = Path.Combine(SharedDirectory, hero);
            if (!visitor.OwnsDataFolder && Directory.Exists(shared))
            {
                entries.AddRange(Directory.GetFiles(shared, FileSearchPattern).Select(path => new ActionListEntry(hero, Path.GetFileNameWithoutExtension(path), Shared: true)));
            }
        }
        return entries.OrderBy(e => e.Hero).ThenBy(e => e.Shared).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<string?> ReadAsync(Visitor visitor, ActionListEntry entry, CancellationToken ct = default)
    {
        if (!IsStoredName(entry.Name)) return null;
        if (!entry.Shared) return await store.ReadAsync(KeyOf(visitor, entry.Hero, entry.Name), ct);
        var path = PathOf(entry.Hero, entry.Name);
        return File.Exists(path) ? await File.ReadAllTextAsync(path, ct) : null;
    }

    public Task SaveAsync(Visitor visitor, string hero, string name, string text, CancellationToken ct = default) =>
        store.WriteAsync(KeyOf(visitor, hero, name), text, ct);

    public Task DeleteAsync(Visitor visitor, string hero, string name, CancellationToken ct = default) =>
        IsStoredName(name) ? store.DeleteAsync(KeyOf(visitor, hero, name), ct) : Task.CompletedTask;

    public string PathOf(string hero, string name) => Path.Combine(SharedDirectory, hero, $"{name}{FileExtension}");

    private static string KeyOf(Visitor visitor, string hero, string name) => visitor.Key($"{DataFolderNames.ActionListsFolder}/{hero}/{name}{FileExtension}");
}
