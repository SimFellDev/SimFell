using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.Gems;

public sealed class GemTuning : RecordTuning
{
    private readonly record struct ValueKey(int NodeId, GemValue Value);

    private IReadOnlyDictionary<ValueKey, double> _amounts = new Dictionary<ValueKey, double>();

    internal void Set(GemNode node, GemValue value, double amount) =>
        _amounts = new Dictionary<ValueKey, double>(_amounts) { [new ValueKey(node.Id, value)] = amount };

    internal IReadOnlyList<GemNode> NodesOf(IReadOnlyList<GemNode> compiled) => _amounts.Count == 0 ? compiled : [.. compiled.Select(NodeOf)];

    internal GemNode NodeOf(GemNode compiled)
    {
        Dictionary<GemValue, double>? values = null;
        foreach (var value in compiled.Values.Keys)
        {
            if (!_amounts.TryGetValue(new ValueKey(compiled.Id, value), out var amount)) continue;
            values ??= new Dictionary<GemValue, double>(compiled.Values);
            values[value] = amount;
        }
        return values == null ? compiled : compiled.WithValues(values);
    }
}
