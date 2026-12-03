# 0334. Elarion's Focus: regeneration at the rate held since the last reading, costs paid as the cast completes

Status: Accepted

## Context

- Focus regenerates at `Elarion.FocusPerSecond` raised by Haste. Haste changes whenever an aura is gained or removed.
- Every Focus cost is paid as the cast completes, not as it starts (per the user). Highwind Arrow pays its 30 Focus at the
  end of its 2 s cast.
- A Focus cost is the base cost times Event Horizon's multiplier and the ability's own multiplier (an Empowered
  Multishot), not rounded. A free cast (Celestial Impetus, Resurgent Winds) costs nothing.
- An action list waiting for Focus needs a moment to act again.
- Test times are whole milliseconds. A hasted cast's regeneration therefore moves by a few thousandths of Focus.

## Decision

- `Elarion.RegenerateFocus` adds the Focus regenerated since the last regeneration at the rate then, and reads the rate
  again. `Elarion.Initialize` calls it on every `Auras.OnGained` and `Auras.OnRemoved`, so the rate follows Haste.
- A cast reads the Focus up to its moment through `Elarion.FocusAt`. `Elarion.OnFightBegins` schedules a regeneration
  every `Elarion.FocusTickSeconds` (0.1 s), and each lets a waiting action list act again.
- `ElarionAbility.CostAt` is `FocusCost` times `Elarion.FocusCostMultiplier`, unrounded. `CelestialShot.CostAt` and
  `HighwindArrow.CostAt` return zero for a free cast, and `Multishot.CostAt` applies `Multishot.EmpoweredCostMultiplier`.
- Each ability calls `ElarionAbility.Pay` from `Execute`, as the cast completes.
- `ElarionResourceEconomy` reads an ability's cost from its Focus spent events, not from the Focus bar, because Focus
  keeps regenerating while a cast goes on. It reads a cast's net Focus from the bar once the hero is free again: the
  cast's gain or cost plus the Focus regenerated while busy.
- `ElarionResourceEconomy.NetTolerance` is 0.01 Focus.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Elarion.cs`: `Elarion.FocusTickSeconds`, `Elarion.Initialize`,
  `Elarion.RegenerateFocus`, `Elarion.FocusAt`, `Elarion.FocusCostMultiplier`, `Elarion.OnFightBegins`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/ElarionAbility.cs`: `ElarionAbility.CostAt`, `ElarionAbility.Pay`
- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/HighwindArrow.cs`: `HighwindArrow.CostAt`, `HighwindArrow.Execute`
- `tests/FellowshipSim.Tests/Functional/Elarion/ElarionResourceEconomy.cs`: `ElarionResourceEconomy.NetTolerance`,
  `Highwind_Arrow_Costs_Its_Focus_When_The_Cast_Completes`
