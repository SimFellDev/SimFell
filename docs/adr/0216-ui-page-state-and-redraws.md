# 0216. Page state outlives its page, and pages on show redraw on state events

Status: Accepted

## Context

The desktop app keeps each page alive in its tab, so a page can be on show when another tab changes its state. A
component redraws on its own parameters and event callbacks; a change to a scoped state object with the same
parameters does not redraw it. The Import dialog sits over the Hero tab.

## Decision

- A build loaded from a sim's result swaps `State.Editor` while `HeroEditor` is shown. `HeroEditor`'s parameters stay
  the same, so it subscribes to `State.Changed` (`OnStateChanged`) and redraws on it.
- `RankedChoices` calls back through a `Func`, not an `EventCallback`, so a child's change redraws only the child.
  `HeroEditor.Set` calls `StateHasChanged` itself, so its counts and every stepper's room update.
- `Sim.OnStateChanged` redraws the Sim page, so a build loaded from a result tab shows at once.
- `Sim.ImportProfileAsync` and `Sim.UseBuild` call `State.NotifyChanged`, so the hero editor under the Import dialog
  redraws with the new build.
- `ModesTab` keys `ActionListsCard` by `State.Build.Hero`. Each hero has its own editor, and a hero's edits stay while
  another hero's build shows.
- `AplDebuggerState` is kept for the circuit or window while another page shows, and keeps only the latest traced
  fight. `OpenSimFight` opens a sim result's typical fight; `OpenActionList` opens the APL Editor's action list, fought
  with a build and fight picked on the debugger. Both raise `Opened`.
- `AplDebuggerPage` handles `AplDebuggerState.Opened` in `OnOpened`, so a fight given to the page while it shows is
  taken at once.
- `AplDebuggerPage.RunAsync` traces one fight with `Engine.TraceFightAsync`. With a sim result passed, it compares the
  traced casts with the sim's typical fight's casts, and a difference shows a warning that the engine has changed since
  the sim ran.
- `MainLayout` opens a review started from the Log Replay page when its job is done, whichever page is showing,
  because the layout follows jobs through `Followed.TakeDone`.

## Code

- `src/FellowshipSim.UI/Build/HeroEditor.razor`: `HeroEditor.OnInitializedAsync`, `HeroEditor.OnStateChanged`,
  `HeroEditor.Set`
- `src/FellowshipSim.UI/Pages/Sim.razor`: `Sim.OnStateChanged`, `Sim.ImportProfileAsync`, `Sim.UseBuild`
- `src/FellowshipSim.UI/Pages/ModesTab.razor`: `ActionListsCard` `@key`
- `src/FellowshipSim.UI/Debugger/AplDebuggerState.cs`: `AplDebuggerState.OpenSimFight`,
  `AplDebuggerState.OpenActionList`, `AplDebuggerState.Opened`
- `src/FellowshipSim.UI/Debugger/AplDebuggerPage.razor`: `AplDebuggerPage.OnOpened`, `AplDebuggerPage.RunAsync`
- `src/FellowshipSim.UI/Layout/MainLayout.razor`: `MainLayout.OnChanged`
