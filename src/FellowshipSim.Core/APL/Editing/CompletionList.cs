namespace FellowshipSim.Core.APL.Editing;

public sealed record CompletionList(IReadOnlyList<Completion> Items, int From, int To);
