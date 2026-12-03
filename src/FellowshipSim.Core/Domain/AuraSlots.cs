using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

internal static class AuraSlots
{
    private static readonly ConcurrentDictionary<string, int> Slots = new(StringComparer.Ordinal);
    private static int _count;

    public static int Count => Volatile.Read(ref _count);

    public static int Of(string key) => Slots.GetOrAdd(key, static _ => Interlocked.Increment(ref _count) - 1);
}
