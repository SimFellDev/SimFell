using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Overrides;

public sealed class Tunings
{
    private static class Compiled<T> where T : RecordTuning, new()
    {
        public static readonly T Values = new();
    }

    private readonly Dictionary<Type, RecordTuning>? _copies;

    private readonly Dictionary<RetunedAura, AuraDef> _auras = [];

    private readonly HashSet<Type> _records = [];

    private readonly HashSet<int> _gemNodes = [];

    private Tunings() { }

    internal Tunings(Dictionary<Type, RecordTuning> copies) => _copies = copies;

    public static Tunings Default { get; } = new();

    public T Of<T>() where T : RecordTuning, new() =>
        _copies != null && _copies.TryGetValue(typeof(T), out var copy) ? (T)copy : Compiled<T>.Values;

    public AuraDef Aura(AuraDef aura)
    {
        if (_copies == null || aura.Retuned is not { } retuned || !ReferenceEquals(retuned.Compiled, aura)) return aura;
        if (_auras.TryGetValue(retuned, out var tuned)) return tuned;
        tuned = retuned.Make(this);
        if (tuned.Duration == SimTime.Infinite && retuned.Compiled.Duration != SimTime.Infinite) tuned = tuned.OverAtOnce();
        _auras.Add(retuned, tuned);
        return tuned;
    }

    public static Tunings Of(EngineOverrides overrides) => overrides.Entries.Count == 0 && !overrides.HasEveryRecord ? Default : Of(overrides, OverrideValues.All);

    internal static Tunings Of(EngineOverrides overrides, IReadOnlyList<TunedValue> values)
    {
        var copies = new TuningCopies();
        foreach (var entry in overrides.Entries)
        {
            foreach (var value in values)
            {
                if (value.IsNamedBy(entry) && value.InRange(entry.Amount)) value.Replace(copies, entry.Amount);
            }
        }
        return copies.ToTunings(overrides.HasEveryRecord);
    }

    public bool HasRecord(Type type)
    {
        for (var record = type; record != null; record = record.DeclaringType)
        {
            if (_records.Contains(record)) return true;
        }
        return false;
    }

    internal void NoteRecord(object record) => NoteRecord(record.GetType());

    internal void NoteRecord(Type record)
    {
        if (_copies == null) return;
        for (var type = record; type != null; type = type.BaseType) _records.Add(type);
    }

    public bool HasGemNode(GemNode node) => _gemNodes.Contains(node.Id);

    internal void NoteGemNode(GemNode node)
    {
        if (_copies != null) _gemNodes.Add(node.Id);
    }

    internal static Tunings SetOnce(Tunings? current, Tunings value, object record)
    {
        if (current != null) throw new InvalidOperationException("The tunings of a hero, talent or gear record are set once, before the record reads a value.");
        value.NoteRecord(record);
        return value;
    }
}
