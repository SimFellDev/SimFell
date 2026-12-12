using FellowshipSim.Core.Dungeons;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed record DungeonEntry(string Name, bool BuiltIn = false);

public sealed class DungeonStore(IBlobStore store)
{
    private const string Extension = ".simc";

    public async Task<IReadOnlyList<DungeonEntry>> ListAsync(Visitor visitor, CancellationToken ct = default)
    {
        var prefix = visitor.Key(DataFolderNames.DungeonsFolder);
        var own = (await store.ListAsync(prefix, ct))
            .Where(key => key.EndsWith(Extension, StringComparison.Ordinal) && key.LastIndexOf('/') == prefix.Length)
            .Select(key => new DungeonEntry(key[(prefix.Length + 1)..^Extension.Length]))
            .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase);
        return DefaultDungeons.Names.Select(name => new DungeonEntry(name, BuiltIn: true)).Concat(own).ToList();
    }

    public async Task<string?> ReadAsync(Visitor visitor, DungeonEntry entry, CancellationToken ct = default) =>
        entry.BuiltIn ? DefaultDungeons.Read(entry.Name)
        : ActionListStore.IsStoredName(entry.Name) ? await store.ReadAsync(KeyOf(visitor, entry.Name), ct)
        : null;

    public Task SaveAsync(Visitor visitor, DungeonProfile dungeon, CancellationToken ct = default)
    {
        if (!ActionListStore.IsValidName(dungeon.Name))
        {
            throw new ArgumentException("A dungeon name has letters, digits, spaces, '_' and '-', up to 64 characters.", nameof(dungeon));
        }
        return store.WriteAsync(KeyOf(visitor, dungeon.Name), dungeon.Format(), ct);
    }

    public Task DeleteAsync(Visitor visitor, DungeonEntry entry, CancellationToken ct = default) =>
        !entry.BuiltIn && ActionListStore.IsStoredName(entry.Name) ? store.DeleteAsync(KeyOf(visitor, entry.Name), ct) : Task.CompletedTask;

    private static string KeyOf(Visitor visitor, string name) => visitor.Key($"{DataFolderNames.DungeonsFolder}/{name}{Extension}");
}
