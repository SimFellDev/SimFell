using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed record ProfileEntry(string Hero, string Name);

public sealed class ProfileStore(IBlobStore store)
{
    private const string Extension = ".simc";

    public async Task<IReadOnlyList<ProfileEntry>> ListAsync(Visitor visitor, IEnumerable<string> heroes, CancellationToken ct = default)
    {
        var entries = new List<ProfileEntry>();
        foreach (var hero in heroes)
        {
            var prefix = visitor.Key($"{DataFolderNames.ProfilesFolder}/{hero}");
            entries.AddRange((await store.ListAsync(prefix, ct))
                .Where(key => key.EndsWith(Extension, StringComparison.Ordinal) && key.LastIndexOf('/') == prefix.Length)
                .Select(key => new ProfileEntry(hero, key[(prefix.Length + 1)..^Extension.Length])));
        }
        return entries.OrderBy(e => e.Hero).ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task<string?> ReadAsync(Visitor visitor, ProfileEntry entry, CancellationToken ct = default) =>
        ActionListStore.IsStoredName(entry.Name) ? store.ReadAsync(KeyOf(visitor, entry), ct) : Task.FromResult<string?>(null);

    public Task SaveAsync(Visitor visitor, ProfileEntry entry, string profile, CancellationToken ct = default)
    {
        if (!ActionListStore.IsValidName(entry.Name))
        {
            throw new ArgumentException("A build name has letters, digits, spaces, '_' and '-', up to 64 characters.", nameof(entry));
        }
        return store.WriteAsync(KeyOf(visitor, entry), profile, ct);
    }

    public Task DeleteAsync(Visitor visitor, ProfileEntry entry, CancellationToken ct = default) =>
        ActionListStore.IsStoredName(entry.Name) ? store.DeleteAsync(KeyOf(visitor, entry), ct) : Task.CompletedTask;

    private static string KeyOf(Visitor visitor, ProfileEntry entry) => visitor.Key($"{DataFolderNames.ProfilesFolder}/{entry.Hero}/{entry.Name}{Extension}");
}
