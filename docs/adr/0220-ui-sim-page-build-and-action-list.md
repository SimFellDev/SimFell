# 0220. The Sim page keeps one action list per hero beside the build

Status: Accepted

## Context

A build names its hero, and an action list belongs to one hero. A profile from Import has a build and can have its own
action list. The Sim page opens with a new build and reopens the last build open, and a sim's run loaded from outside the
page changes the page's build.

## Decision

- `CompareRow` is one run of a compare: the saved build `Saved`, or the editor's build when `Saved` is null, with the
  action list `ListValue` in the picker's form. An empty `ListValue` is the hero's default list.
- Setting `SimPageState.Editor` to a build of another hero swaps in that hero's action list: the one last picked for
  them, else their default list.
- `SimPageState.BuildPlaced` is true once a build replaced the first new build: a load, an import, a share link or a
  sim's run. The page opens the last build open only while it is false.
- `SimPageState.ImportedBuildToSave` is true after the Import dialog put in a build, until the Hero tab's editor saves
  it. The save is under the build's own name when that name is free, else under the name the save dialog asks for.
- `SimPageState.ImportProfile` applies the profile's build first. A build of another hero swaps in that hero's action
  list, and the profile's own action list then replaces it.
- `SimPageState.ActionListValue` holds the picked action list as `kept/hero/name`, by default
  `builtin/<hero>/<default name>`. It is empty for an action list from an imported profile.
- `SimPageState.Changed` is raised when something outside the Sim page changes its build, such as a loaded sim's run, so
  the page shows the new build.

## Code

- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `CompareRow`, `SimPageState.Editor`, `SimPageState.BuildPlaced`,
  `SimPageState.ImportedBuildToSave`, `SimPageState.ImportProfile`, `SimPageState.ActionListValue`,
  `SimPageState.Changed`
