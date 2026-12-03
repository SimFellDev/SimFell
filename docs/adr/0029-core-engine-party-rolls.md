# 0029. Heal, area heal and enemy hit rolls are on the party's dice and follow the game's native rolls

Status: Accepted

## Context

- A fight has two random streams: `SimulationContext.Rng` for the hero's damage rolls and `SimulationContext.PartyRng`.
  A hero's damage rolls stay identical with and without its heals, its area heals and the enemies' hits when those roll
  on `PartyRng`.
- The game's heal driver 0x1450DE250 rolls the crit over its outcome table (0x1450DE43C, 0x145108350, the crit slot alone).
  The heal formula 0x145107770 rolls the spread on every heal and tick (0x1451077A0).
- An enemy hit's outcome is one native roll over the hit's table (0x14510C4D0): miss, dodge, parry, block and crit in that
  order, each over its chance. A roll under a slot's chance is that slot's outcome. Otherwise the chance comes off the roll.
  Past every slot the hit is a hit.
- The native SpreadRoll is (rand() & 0x7FFF) / 32767 - 0.5 (native 0x14510C5D0 to 0x14510C5F2), uniform in [-0.5, 0.5).
  The spread multiplier is 1 + spread x SpreadRoll (native 0x145107A0D, 0x145107A17). A `DefaultSpread` of 0.2 is a band of
  +-10%.

## Decision

- `HealRolls`, `MemberRolls` and `IncomingRolls` draw every roll on `SimulationContext.PartyRng`. They are the
  `IOutcomeSource` heal, area heal member and incoming hit members of `RandomOutcomeSource` and of a replay's sources.
- `HealRolls.Resolve` rolls the crit under min(crit chance, 1) for a heal that can crit, then the spread
  1 + spread x (u - 0.5). A heal with no crit chance and no spread rolls nothing.
- `IncomingRolls.Outcome` follows the native table roll. A hit with every chance 0 rolls nothing.
- `IncomingRolls.SpreadRollHalfWidth` is 0.5, and `IncomingRolls.Spread` returns 1 + spread x SpreadRoll. A spread of 0 rolls
  nothing.
- `IncomingRolls.LogNormal` returns exp(sigma x z - sigma^2 / 2), mean 1, with z a standard normal from two rolls (Box and
  Muller, 1958). Its coefficient of variation is sqrt(exp(sigma^2) - 1). A sigma of 0 rolls nothing.
- `MemberRolls.Select` draws an area heal's members.

## Code

- `src/FellowshipSim.Core/Engine/HealRolls.cs`: `HealRolls.Resolve`
- `src/FellowshipSim.Core/Engine/MemberRolls.cs`: `MemberRolls.Select`
- `src/FellowshipSim.Core/Engine/IncomingRolls.cs`: `IncomingRolls.Outcome`, `IncomingRolls.SpreadRollHalfWidth`,
  `IncomingRolls.Spread`, `IncomingRolls.LogNormal`
