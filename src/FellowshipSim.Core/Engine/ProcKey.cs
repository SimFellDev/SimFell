using System.Collections.Concurrent;

namespace FellowshipSim.Core.Engine;

public sealed class ProcKey
{
    private static readonly ConcurrentDictionary<string, ProcKey> Keys = new(StringComparer.OrdinalIgnoreCase);

    private ProcKey(string name) => Name = name;

    public string Name { get; }

    public static ProcKey Of(string name) => Keys.GetOrAdd(name, static text => new ProcKey(text));

    public override string ToString() => Name;
}
