namespace FellowshipSim.UI.Apl;

public sealed record ActionList(string Name, IReadOnlyList<EditorAction> Actions);
