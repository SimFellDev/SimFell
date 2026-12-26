using FellowshipSim.Core.APL;
using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Core.Overrides;

public sealed class TunedValue
{
    private const string RankSeparator = " - ";

    private readonly Func<Tunings, IReadOnlyList<double>> _read;
    private readonly Action<TuningCopies, double> _replace;

    private TunedValue(OverrideKind kind, Type record, string? recordName, string slug, Func<Tunings, IReadOnlyList<double>> read,
        Action<TuningCopies, double> replace, bool isWhole = false, bool isByRank = false)
    {
        Kind = kind;
        Record = record;
        RecordName = recordName;
        Slug = slug;
        IsWhole = isWhole;
        IsByRank = isByRank;
        _read = read;
        _replace = replace;
    }

    public OverrideKind Kind { get; }

    public Type Record { get; }

    public string? RecordName { get; }

    public GemNode? Node { get; private init; }

    public string Slug { get; }

    public bool IsWhole { get; }

    public bool IsByRank { get; }

    public IReadOnlyList<double> Defaults => _read(Tunings.Default);

    public bool IsNamedBy(EngineOverride entry) => entry.Kind == Kind && entry.Value == Slug
        && (Node == null && AplNames.SameName(entry.Record, Record.Name) || RecordName is { } name && AplNames.SameName(entry.Record, name));

    public double? Least => Defaults.All(value => value >= 0) ? 0 : IsWhole ? -Most : null;

    public double? Most => IsWhole ? AbilityFields.MostWholeNumber : null;

    public bool InRange(double amount) => double.IsFinite(amount) && (!IsWhole || double.IsInteger(amount)) && !(amount < Least) && !(amount > Most);

    public string Range(double amount) => !IsWhole ? AbilityFields.NumberRange : double.IsInteger(amount) ? AbilityFields.WholeNumbers(Least ?? 0, Most ?? 0) : AbilityFields.WholeNumber;

    internal void Replace(TuningCopies copies, double amount) => _replace(copies, amount);

    internal static TunedValue OfGemNode(Type gem, GemNode node, GemValue value) =>
        new(OverrideKind.Gem, gem, node.Name.Replace(RankSeparator, " "), Snake(value.ToString()), tunings => [tunings.Of<GemTuning>().NodeOf(node).Value(value)],
            (copies, amount) => copies.Of<GemTuning>().Set(node, value, amount), isWhole: CountNames.IsCount(gem.Name, value.ToString())) { Node = node };

    private static string Snake(string name) =>
        string.Concat(name.Select((letter, at) => at > 0 && char.IsUpper(letter) ? $"_{letter}" : letter.ToString())).ToLowerInvariant();

    internal static TunedValue Number<T>(OverrideKind kind, Type record, string? recordName, string slug, Func<T, double> read, Action<T, double> set)
        where T : RecordTuning, new() =>
        new(kind, record, recordName, slug, tunings => [read(tunings.Of<T>())], (copies, amount) => set(copies.Of<T>(), amount));

    internal static TunedValue Whole<T>(OverrideKind kind, Type record, string? recordName, string slug, Func<T, int> read, Action<T, int> set)
        where T : RecordTuning, new() =>
        new(kind, record, recordName, slug, tunings => [read(tunings.Of<T>())], (copies, amount) => set(copies.Of<T>(), (int)amount), isWhole: true);

    internal static TunedValue ByRank<T>(OverrideKind kind, Type record, string? recordName, string slug, Func<T, IReadOnlyList<double>> read,
        Action<T, IReadOnlyList<double>> set) where T : RecordTuning, new() =>
        new(kind, record, recordName, slug, tunings => read(tunings.Of<T>()), (copies, amount) =>
        {
            var tuning = copies.Of<T>();
            set(tuning, [.. read(tuning).Select(_ => amount)]);
        }, isByRank: true);
}
