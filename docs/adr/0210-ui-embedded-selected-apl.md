# 0210. ActionListsCard is the APL Editor and the Sim page's Selected APL

Status: Accepted

## Context

- The APL Editor page edits any hero's lists. The Sim page's Modes tab, with a hero set, runs one list of that hero.
- With Compare on, each run picks its own list.
- Another hero's lists are of no use to a new hero.
- On a stream, a folder path would show the user's name.
- `ActionListsState` is kept for the circuit or window, so unsaved edits last while another page shows.

## Decision

- `ActionListsCard` on the APL Editor page edits any hero's lists. Embedded (`Hero` set) it is the sim's Selected APL:
  the hero's list picker, then the picked list's editor under the edit button.
- `Selected` is the list the Sim page runs, as kept/hero/name, and is empty for an imported list. `SelectedName` is its
  name and `SelectedText` its text, null for the hero's default list.
- `OnSaved` is called after a save, so the Sim page's other pickers list the new list.
- `Disabled` switches the picker and the editor off. The `.selected-apl.off` style greys the picker with a not-allowed
  cursor.
- `OnParametersSetAsync` opens the Sim page's list when it changed outside the editor: an import, a sim run again,
  another hero's list. A pick or load under way (`_loading`) has set the editor's list already.
- `OnInitializedAsync` reloads `State.Saved`, so a list saved in the other editor (the APL Editor's or the Modes tab's)
  is in the picker.
- `OpenHero` opens the new hero's built-in default list, and the saved lists show that hero's alone.
- `Save` in the embedded editor saves the visitor's own list under its name, and any other list (built-in, shared,
  imported) as a copy named in the save dialog. The save's toast names no folder.
- `SaveThenContinue` keeps the pending question after a failed save (`State.HasEdits` stays true), with the reason in
  the status.
- `_pickerKey` re-creates the pickers, so a pick cancelled for unsaved changes shows the list still open.
- `StoreConditionMode` keeps the chosen condition mode until the page reloads when the JS module fails.
- `ActionListsState.TextList` holds the name and text of the list last opened from text (an imported profile's or a
  sim's), null before one. The embedded picker keeps it as an option after a saved list is picked.

## Code

- `src/FellowshipSim.UI/Apl/ActionListsCard.razor`: `ActionListsCard.Selected`, `ActionListsCard.SelectedName`,
  `ActionListsCard.SelectedText`, `ActionListsCard.OnSaved`, `ActionListsCard.Disabled`,
  `ActionListsCard.OnParametersSetAsync`, `ActionListsCard.OnInitializedAsync`, `ActionListsCard.OpenHero`,
  `ActionListsCard.Save`, `ActionListsCard.SaveThenContinue`, `ActionListsCard._pickerKey`,
  `ActionListsCard.StoreConditionMode`
- `src/FellowshipSim.UI/Apl/ActionListsCard.razor.css`: `.selected-apl.off`
- `src/FellowshipSim.UI/Apl/ActionListsState.cs`: `ActionListsState`, `ActionListsState.TextList`
