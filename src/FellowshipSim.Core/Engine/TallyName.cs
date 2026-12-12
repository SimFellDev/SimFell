using System.Collections.Concurrent;

namespace FellowshipSim.Core.Engine;

public sealed class TallyName
{
    private static readonly ConcurrentDictionary<string, TallyName> Exact = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, TallyName> Folds = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Lock Gate = new();
    private static int _count;

    private TallyName(string name, TallyName? folded)
    {
        Name = name;
        Index = _count++;
        Folded = folded ?? this;
    }

    public string Name { get; }

    public int Index { get; }

    public TallyName Folded { get; }

    public static TallyName Of(string name) => Exact.TryGetValue(name, out var tallyName) ? tallyName : Add(name);

    private static TallyName Add(string name)
    {
        lock (Gate)
        {
            if (Exact.TryGetValue(name, out var tallyName)) return tallyName;
            var folded = Folds.TryGetValue(name, out var fold) ? fold : null;
            tallyName = new TallyName(name, folded);
            if (folded == null) Folds[name] = tallyName;
            Exact[name] = tallyName;
            return tallyName;
        }
    }

    public override string ToString() => Name;
}
