# 0337. Starfall Volleys overlap, each with its own end, and Skylit Grace has a stack for each

Status: Accepted

## Context

- Two Starfall Volleys overlap. A second cast while the first is falling strikes as often as a lone volley, and each ends
  8 s after its own cast. Repeating Stars brings two casts this close in game, and Skylit Grace's talent text confirms
  volleys overlap.
- An arrow due at the same moment as the volley ends still falls.
- Skylit Grace (talent 200): each Starfall Volley falling gives Skystrider's Grace the full Cooldown Acceleration bonus,
  1.2, and the bonuses add up (per the user, confirmed in game). Effect 2316 has `AggregateBySource` and
  `StackCountMax` in the game data. Effect 2316 is not in the combat logs (fXyzwGcQkTrLD34R fight 4 has the talent).
- Skylit Grace takes 8 x 1.2 = 9.6 s off Skystrider's Grace per Starfall Volley.
- At Haste 0.5, a volley's 667 ms period rounds past the end of the 8 s volley.

## Decision

- `StarfallVolley` keeps a `Volley` for each cast, with its own target, end, hasted period, arrow timer and end event.
  `StarfallVolley.ActiveCount` is the number falling.
- `StarfallVolley.EndVolley` queues the end again at the same moment when the volley's arrow timer is due by then, so the
  arrow falls first.
- `SkylitGrace.Buff` is an internal aura. `SkylitGrace.Bind` sets its stacks to `StarfallVolley.ActiveCount` on every
  `VolleyBegan` and `VolleyEnded`, and adds `SkylitGrace.Acceleration` times the stacks to Skystrider's Grace through
  `Hero.CooldownAccelerations`.
- `ElarionAbilities.Two_Starfall_Volleys_Fall_At_Once_And_Each_Ends_8_Seconds_After_Its_Cast` and the Skylit Grace test of
  `ElarionCooldowns` reset Starfall Volley's cooldown to cast the second volley 1.5 s after the first.
- `ElarionHasteBreakpoints.Starfall_Volley_Strikes_On_Cast_And_Once_Per_Full_Hasted_Second_Of_8` tests Haste 0.51 in
  place of 0.5.

## Code

- `src/FellowshipSim.Core/Heroes/Elarion/Abilities/StarfallVolley.cs`: `StarfallVolley.Execute`, `StarfallVolley.EndVolley`,
  `StarfallVolley.ActiveCount`, `StarfallVolley.Volley`
- `src/FellowshipSim.Core/Heroes/Elarion/Talents/SkylitGrace.cs`: `SkylitGrace.Buff`, `SkylitGrace.Bind`,
  `SkylitGrace.VolleysChanged`
- `tests/FellowshipSim.Tests/Functional/Elarion/ElarionAbilities.cs`:
  `Two_Starfall_Volleys_Fall_At_Once_And_Each_Ends_8_Seconds_After_Its_Cast`
- `tests/FellowshipSim.Tests/Functional/Elarion/ElarionCooldowns.cs`: the Skylit Grace tests
- `tests/FellowshipSim.Tests/Functional/Elarion/ElarionHasteBreakpoints.cs`:
  `Starfall_Volley_Strikes_On_Cast_And_Once_Per_Full_Hasted_Second_Of_8`
