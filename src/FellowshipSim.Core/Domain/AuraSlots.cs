using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

internal static class AuraSlots
{
    private const char LoggedKeyPrefix = '#';
    private const int Unassigned = -1;

    private static readonly ConcurrentDictionary<string, Entry> Entries = new(StringComparer.Ordinal);
    private static int _count;

    public static int Count => Volatile.Read(ref _count);

    public static AuraId Of(AuraName aplName, string name, int logId, int sourceId)
    {
        var id = EntryOf(KeyOf(name, logId, sourceId)).Id;
        aplName.Include(id);
        return id;
    }

    public static AuraName NameOf(string slug) => EntryOf(slug).SlugName;

    public static AuraName NameOfAura(string name) => EntryOf(name).AuraName;

    private static Entry EntryOf(string text) =>
        Entries.TryGetValue(text, out var entry) ? entry : Entries.GetOrAdd(text, static key => new Entry(key));

    private static string KeyOf(string name, int logId, int sourceId) =>
        logId > 0 ? (sourceId > 0 ? $"{LoggedKeyPrefix}{logId}@{sourceId}" : $"{LoggedKeyPrefix}{logId}") : name;

    private sealed class Entry(string text)
    {
        private int _slot = Unassigned;
        private AuraName? _slugName;
        private AuraName? _auraName;

        public AuraId Id
        {
            get
            {
                var slot = Volatile.Read(ref _slot);
                if (slot != Unassigned) return new AuraId(slot);
                var assigned = Interlocked.CompareExchange(ref _slot, Interlocked.Increment(ref _count) - 1, Unassigned);
                return new AuraId(assigned == Unassigned ? _slot : assigned);
            }
        }

        public AuraName SlugName =>
            Volatile.Read(ref _slugName) ?? Interlocked.CompareExchange(ref _slugName, new AuraName(text), null) ?? _slugName!;

        public AuraName AuraName => Volatile.Read(ref _auraName) ?? (_auraName = NameOf(APL.AplNames.Slug(text)));
    }
}
