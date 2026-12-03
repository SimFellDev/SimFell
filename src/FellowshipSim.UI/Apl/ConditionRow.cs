using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed class ConditionRow
{
    public string? Join { get; set; }
    public bool Not { get; set; }
    public List<ConditionTerm>? Left { get; set; }
    public List<ConditionComparison> Comparisons { get; set; } = [];
    public List<ConditionRow>? Items { get; set; }
    public bool Collapsed { get; set; }

    public static List<ConditionRow> From(IReadOnlyList<AplConditionItem> items) =>
        items.Select(i => new ConditionRow
        {
            Join = i.Join,
            Not = i.Not,
            Left = i.Left is { } left ? ConditionTerm.From(left) : null,
            Comparisons = i.Comparisons is { } comparisons ? ConditionComparison.From(comparisons) : [],
            Items = i.Items is { } inner ? From(inner) : null,
        }).ToList();

    public ConditionRow Clone() => new()
    {
        Join = Join,
        Not = Not,
        Left = Left?.Select(t => t.Clone()).ToList(),
        Comparisons = Comparisons.Select(c => c.Clone()).ToList(),
        Items = Items?.Select(i => i.Clone()).ToList(),
        Collapsed = Collapsed,
    };
}
