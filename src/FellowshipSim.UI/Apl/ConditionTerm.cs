using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed class ConditionTerm
{
    public string? Operator { get; set; }
    public string? Prefix { get; set; }
    public string? Path { get; set; }
    public double? Number { get; set; }
    public List<ConditionRow>? Items { get; set; }
    public string? Function { get; set; }
    public List<List<ConditionRow>>? Arguments { get; set; }

    public static List<ConditionTerm> From(IReadOnlyList<AplTerm> terms) =>
        terms.Select(t => new ConditionTerm
        {
            Operator = t.Operator,
            Prefix = t.Prefix,
            Path = t.Path,
            Number = t.Number,
            Items = t.Items is { } inner ? ConditionRow.From(inner) : null,
            Function = t.Function,
            Arguments = t.Arguments?.Select(ConditionRow.From).ToList(),
        }).ToList();

    public ConditionTerm Clone() => new()
    {
        Operator = Operator,
        Prefix = Prefix,
        Path = Path,
        Number = Number,
        Items = Items?.Select(r => r.Clone()).ToList(),
        Function = Function,
        Arguments = Arguments?.Select(a => a.Select(r => r.Clone()).ToList()).ToList(),
    };
}
