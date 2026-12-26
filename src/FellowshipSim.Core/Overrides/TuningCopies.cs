namespace FellowshipSim.Core.Overrides;

internal sealed class TuningCopies
{
    private readonly Dictionary<Type, RecordTuning> _byType = [];

    public T Of<T>() where T : RecordTuning, new()
    {
        if (_byType.TryGetValue(typeof(T), out var copy)) return (T)copy;
        var added = (T)Tunings.Default.Of<T>().Copy();
        _byType.Add(typeof(T), added);
        return added;
    }

    public Tunings ToTunings(bool hasEveryRecord = false) => _byType.Count == 0 && !hasEveryRecord ? Tunings.Default : new Tunings(_byType);
}
