using System.Collections.Concurrent;

namespace FellowshipSim.Core.Domain;

internal static class AuraSlots
{
    private const int Unassigned = -1;

    private static readonly ConcurrentDictionary<string, Entry> Entries = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<LoggedAuraKey, Slot> LoggedSlots = new();
    private static int _count;

    public static int Count => Volatile.Read(ref _count);

    public static AuraId Of(AuraName aplName, string name, int logId, int sourceId)
    {
        var id = (logId > 0 ? LoggedSlotOf(new LoggedAuraKey(logId, Math.Max(sourceId, 0))) : EntryOf(name)).Id;
        aplName.Include(id);
        return id;
    }

    public static AuraName NameOf(string slug) => EntryOf(slug).SlugName;

    public static AuraName NameOfAura(string name) => EntryOf(name).AuraName;

    private static Entry EntryOf(string text) =>
        Entries.TryGetValue(text, out var entry) ? entry : Entries.GetOrAdd(text, static key => new Entry(key));

    private static Slot LoggedSlotOf(LoggedAuraKey key) =>
        LoggedSlots.TryGetValue(key, out var slot) ? slot : LoggedSlots.GetOrAdd(key, static _ => new Slot());

    private readonly record struct LoggedAuraKey(int LogId, int SourceId);

    private class Slot
    {
        private int _slot = Unassigned;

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
    }

    private sealed class Entry(string text) : Slot
    {
        private AuraName? _slugName;
        private AuraName? _auraName;

        public AuraName SlugName =>
            Volatile.Read(ref _slugName) ?? Interlocked.CompareExchange(ref _slugName, new AuraName(text), null) ?? _slugName!;

        public AuraName AuraName => Volatile.Read(ref _auraName) ?? (_auraName = NameOf(APL.AplNames.Slug(text)));
    }
}
