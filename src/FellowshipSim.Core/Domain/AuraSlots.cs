using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

internal static class AuraSlots
{
    private const char LoggedKeyPrefix = '#';

    private static readonly ConcurrentDictionary<string, AuraId> Ids = new(StringComparer.Ordinal);
    private static int _count;

    public static int Count => Volatile.Read(ref _count);

    public static AuraId Of(string name, int logId, int sourceId) =>
        Ids.GetOrAdd(KeyOf(name, logId, sourceId), static _ => new AuraId(Interlocked.Increment(ref _count) - 1));

    public static AuraId? FindLogged(string key) =>
        key.StartsWith(LoggedKeyPrefix) && Ids.TryGetValue(key, out var id) ? id : null;

    private static string KeyOf(string name, int logId, int sourceId) =>
        logId > 0 ? (sourceId > 0 ? $"{LoggedKeyPrefix}{logId}@{sourceId}" : $"{LoggedKeyPrefix}{logId}") : name;
}
