namespace FellowshipSim.Core.APL.Expressions;

internal sealed class BoundVariables
{
    private readonly Dictionary<string, BoundVariableSlot> _slots = new();

    public BoundVariableSlot Slot(string name) =>
        _slots.TryGetValue(name, out var slot) ? slot : _slots[name] = new BoundVariableSlot();

    public IEnumerable<KeyValuePair<string, BoundVariableSlot>> Slots => _slots;
}
