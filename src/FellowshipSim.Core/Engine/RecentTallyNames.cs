using System.Runtime.CompilerServices;

namespace FellowshipSim.Core.Engine;

public sealed class RecentTallyNames
{
    private const int SlotCount = 64;

    private readonly string?[] _names = new string?[SlotCount];
    private readonly TallyName?[] _tallyNames = new TallyName?[SlotCount];

    public TallyName Of(string name)
    {
        var recent = RuntimeHelpers.GetHashCode(name) & (SlotCount - 1);
        if (ReferenceEquals(_names[recent], name)) return _tallyNames[recent]!;
        var tallyName = TallyName.Of(name);
        _names[recent] = name;
        _tallyNames[recent] = tallyName;
        return tallyName;
    }
}
