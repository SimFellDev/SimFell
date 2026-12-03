# 0336. Skystrider's Supremacy empowers a Multishot before a Focused Expanse charge

Status: Accepted

## Context

- When Skystrider's Supremacy and a Focused Expanse charge can both empower a Multishot, the Supremacy is used and the
  Focused Expanse charge kept.
- The plain Supremacy is 4 s and uses nothing up. With Fervent Supremacy it is 4 charges, and the Focused Expanse charge
  is used only once those are gone.
- Skystrider's Supremacy empowers the Multishots started in the 4 s after its cast. In game a player has some lag between
  the Supremacy and the first Multishot. `ReactionDelays.Measured` has a global cooldown median of 0 s over 29 Rime fights
  of patch 0.5.0.0.

## Decision

- `Multishot.EmpoweringBuffs` is an ordered list of `Multishot.EmpoweringBuff`. `Multishot.Execute` takes the first one up
  at the cast and calls its `Use`.
- `SkystridersSupremacy.Connect` inserts its buff at index 0. Its `Use` takes a stack only when `ChargesGranted` is above
  zero.
- `FocusedExpanse.Bind` appends its buff, and its `Use` takes a charge.
- `ElarionHasteBreakpoints.Skystriders_Supremacy_Empowers_The_Multishots_Started_In_4_Seconds` casts each Multishot as
  soon as the global cooldown allows, with no delay after the Supremacy cast, as `ReactionDelays.Measured` has after a
  global cooldown. It expects 1 + floor(4 / (1.5 / (1 + haste))) empowered Multishots: 3 at no haste, 4 from 12.5%, 5
  from 50% and 6 from 87.5%.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/Multishot.cs`: `Multishot.EmpoweringBuffs`, `Multishot.EmpoweringBuff`,
  `Multishot.Execute`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/SkystridersSupremacy.cs`: `SkystridersSupremacy.Connect`
- `src/FellowshipSim.Core/Heroes/Elarion/Talents/FocusedExpanse.cs`: `FocusedExpanse.Bind`
- `tests/FellowshipSim.Tests/Functional/Elarion/ElarionHasteBreakpoints.cs`:
  `ElarionHasteBreakpoints.Skystriders_Supremacy_Empowers_The_Multishots_Started_In_4_Seconds`
