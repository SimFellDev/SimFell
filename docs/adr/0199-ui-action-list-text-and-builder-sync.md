# 0199. The action-list text and the builder's lists follow each other through the engine

Status: Accepted

## Context

- The editor and the engine read one grammar of action-list text.
- Lists written back from text that came from the text would reformat the text being typed.
- A builder write waiting for its delay would overwrite a text edit.
- A visit to the page can end inside a write's delay, and `ActionListsState` keeps the editor's lists for the next visit.
- `CodeField` marks a parse error itself.
- Every edit gives the editor new lists.

## Decision

- `ActionListModel` leaves parsing and writing of action-list text to the engine (`ISimEngine.ParseActionListAsync`,
  `ISimEngine.WriteActionListAsync`).
- `ActionListsCard.WriteText` writes the text 250 ms after the last change to the actions. Lists read from the text
  (`_fromText`) are not written back. With `State.TextEdited` the write stops, and the status names the text edit that
  does not parse; that edit replaces the lists once it parses.
- `ActionListsCard.Write` drops its text when `State.TextEdited` is true.
- `ActionListsCard.ReadLater` puts the text into the lists 400 ms after the last edit, when it parses, and cancels the
  pending builder write `_write`.
- `ActionListsCard.LoadFromText` sets `_fromText` while it replaces the editor's lists.
- A failed read of the text names its own message for a failure other than a `SimEngineException`.
- `ActionListsCard.OnInitializedAsync` on a later visit writes the text again, or reads a text edit not yet in the lists
  again.
- `ActionListsCard.PickSavedNow` sets `State.Text` to the saved list's own text, which stays the list's text until the
  editor writes its own. A saved list that does not parse opens the Action list text tab (`State.TextOpen`).
- `ActionListsState.TextEdited` is true for a text edit not yet in the editor's lists: it waits for its delay or does not
  parse.
- `ActionListsState.HasEdits` compares `Editor.Lists` to `CleanLists` by reference.

## Code

- `src/FellowshipSim.UI/Apl/ActionListModel.cs`: `ActionListModel`
- `src/FellowshipSim.UI/Apl/ActionListsCard.razor`: `ActionListsCard.WriteText`, `ActionListsCard.Write`,
  `ActionListsCard.ReadLater`, `ActionListsCard.Read`, `ActionListsCard.LoadFromText`,
  `ActionListsCard.OnInitializedAsync`, `ActionListsCard.PickSavedNow`
- `src/FellowshipSim.UI/Apl/ActionListsState.cs`: `ActionListsState.TextEdited`, `ActionListsState.TextOpen`,
  `ActionListsState.CleanLists`, `ActionListsState.HasEdits`
