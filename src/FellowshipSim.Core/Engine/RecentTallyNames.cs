using System.Runtime.CompilerServices;

namespace FellowshipSim.Core.Engine;

public sealed class RecentTallyNames
{
    private const int Size = 64;

    private readonly string?[] _names = new string?[Size];
    private readonly TallyName?[] _tallyNames = new TallyName?[Size];

    public TallyName Of(string name)
    {
        int recent = RuntimeHelpers.GetHashCode(name) & (Size - 1);
        if (ReferenceEquals(_names[recent], name)) return _tallyNames[recent]!;
        var tallyName = TallyName.Of(name);
        _names[recent] = name;
        _tallyNames[recent] = tallyName;
        return tallyName;
    }
}
