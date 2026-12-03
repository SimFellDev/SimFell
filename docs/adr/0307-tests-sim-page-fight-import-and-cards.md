# 0307. The Sim page names an imported dungeon as a file and shows incoming damage cards by role

Status: Accepted

## Context

- A saved dungeon's name is a file name.
- A DPS hero has no incoming damage fields.

## Decision

- `SimPageState.LoadImportedFight` passes the dungeon's name through `ActionListStore.ValidName`. The dungeon
  "Cithrel's Fall: 12" becomes "Cithrels Fall 12", without the apostrophe and the colon.
- On the Sim page's Modes tab (`ModesTab`), `IncomingDamageCards`, with the Damage pattern card and its fight import, show
  when `SimPageState.HasIncomingDamageFields` is true, and on that alone. The Dungeon card keeps its log link while
  `SimPageState.IncomingDamageOn` is false.

## Code

- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `SimPageState.LoadImportedFight`, `SimPageState.HasIncomingDamageFields`,
  `SimPageState.IncomingDamageOn`
- `tests/FellowshipSim.Tests/SimPageFightImportTests.cs`: `SimPageFightImportTests`
- `tests/FellowshipSim.Tests/SimPagePatternEditorTests.cs`:
  `SimPagePatternEditorTests.A_Dps_Heros_Page_Has_No_Pattern_Editor_And_No_Fight_Import`
