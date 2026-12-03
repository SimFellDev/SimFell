using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed record EditorAction(
    int Key,
    string Ability = "",
    string? Condition = null,
    AplTargetSelection? TargetSelection = null,
    string? TargetExpression = null,
    string? Comment = null,
    string? Arguments = null,
    string? ActionList = null,
    AplDocumentVariable? Variable = null,
    bool UseOffGcd = false,
    bool UseWhileCasting = false,
    string? InterruptIf = null,
    bool InterruptImmediate = false)
{
    private static int _nextKey;

    public static EditorAction New() => new(Interlocked.Increment(ref _nextKey));

    public static EditorAction From(AplDocumentAction action) => new(
        Interlocked.Increment(ref _nextKey), action.Ability, action.Condition, action.TargetSelection, action.TargetExpression,
        action.Comment, action.Arguments, action.ActionList, action.Variable, action.UseOffGcd, action.UseWhileCasting,
        action.InterruptIf, action.InterruptImmediate);

    public EditorAction Duplicate() => this with { Key = Interlocked.Increment(ref _nextKey) };
}
