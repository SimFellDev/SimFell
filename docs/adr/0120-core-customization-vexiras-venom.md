# 0120. Vexira's Venom's refresh recalculates the tick

Status: Accepted

## Context

- Vexira's Venom is legendary power 420 (effect 2364): Queen's Fang and Arachnid Assault crits apply a poison dealing a share
  of the initial damage accumulatively over a duration.
- Combat logs pWmcV42K39GHTLQX fight 23 (4,702 ticks): each tick is a share of the venom, spaced by the interval shortened by
  Haste, with a partial tick as the venom runs out (@ 15.962). A new crit restarts the duration and keeps the tick timing.
- Game data: the venom's ability adds to and recalculates the periodic effect. With no running effect the tick is the added
  value over the tick count. On a running effect the tick is V_new = (V_old x W_old + added) / W_new, with W the ticks in
  the remaining duration. The call moves the start times alone, leaves the period timer alone and applies nothing. The log
  therefore has no refreshdebuff, and `EffectLogic.CarryOverDuration` gives no carry-over.
- Nearly all of 16,849 refreshes with one crit between two ticks in the 19 Mara fights of data/fights with the venom match the
  formula (T2qLPpmMkrAtJ9B1 fight 18 @ 31.671).
- Ticks never crit (effect 2364 preset `Empty`).

## Decision

- A first crit's tick is the added value over `VexirasVenom.TicksPerVenom`.
- A crit on a running venom sets the tick to `VexirasVenom.RefreshedTick`, restarts the duration and refreshes the periodic
  effect with its period timer running.
- `VexirasVenom.TicksIn` counts the ticks in a running venom's remaining seconds: the next tick plus the unhasted ticks after
  it. With no tick left to come, it is the time since the last tick in unhasted ticks. The terms are the unhasted
  `Constants.TickInterval`, and the period timer's real time to the next tick and since the last.
- The ticks deal damage with `canCrit: false`.

## Code

- `src/FellowshipSim.Core/Customization/Legendaries/VexirasVenom.cs`: `VexirasVenom.TicksPerVenom`, `VexirasVenom.RefreshedTick`, `VexirasVenom.TicksIn`, `VexirasVenom.Venom.Add`
