using FellowshipSim.Engine;
using FellowshipSim.UI.Services;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Apl;

public sealed class ActionListsState(ISimEngine engine)
{
    public ActionListEditor Editor { get; } = new(engine);

    public bool Loaded { get; set; }

    public IReadOnlyList<string> Heroes { get; set; } = [];

    public IReadOnlyList<ActionListEntry> Saved { get; set; } = [];

    public string SelectedSaved { get; set; } = "";

    public string Name { get; set; } = "";

    public (string Name, string Text)? TextList { get; set; }

    public string NewList { get; set; } = "";

    public string Text { get; set; } = "";

    public bool TextOpen { get; set; }

    public MessageState TextStatus { get; set; } = MessageState.None;

    public IReadOnlyList<ActionList>? CleanLists { get; set; }

    public bool TextEdited { get; set; }

    public bool HasEdits => !ReferenceEquals(Editor.Lists, CleanLists) || TextEdited;

    public void MarkClean() => CleanLists = Editor.Lists;
}
