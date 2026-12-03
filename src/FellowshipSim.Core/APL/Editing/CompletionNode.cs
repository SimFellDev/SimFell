
namespace FellowshipSim.Core.APL.Editing;

public sealed class CompletionNode(AplTokenKind? kind)
{
    public OrderedDictionary<string, CompletionNode> Children { get; } = new(StringComparer.Ordinal);
    public AplTokenKind? Kind { get; } = kind;
    public string Detail { get; set; } = "";
    public bool Leaf { get; set; }
}
