# 0367. FluttercallHeal keeps each Pink Flutterfly as a periodic heal on one member

Status: Accepted

## Context

- Fluttercall: Heal is ability 1060: cast 1.2 s (hasted), 39 Mana. Each tick is effect 1445 (`HeroMagicalOT`), logged as
  1001445. Sylvie has `Sylvie.PinkFlutterflies` Pink Flutterflies.
- A Pink Flutterfly stays on its member until a cast calls it away. Game data gives it no duration.
- Effect 1445 has no `TickrateNotAffectedByHaste`. A tick comes each `HotTickPeriod` 3 s divided by Haste.
- Game data `AcquirePinkButterflies` (1088 to 1189) takes an idle flutterfly first, then the one on the member of the
  highest health share, and the one on the cast's target last. A member has one heal over time of it at a time (7747).
- Fluttercall: Restore Life beckons two Pink Flutterflies. Game data (game-data-authority): `GA_Mosse_PinkButterfly_Double`
  188 takes 2 through `AcquirePinkButterflies`. That function ranks an idle flutterfly first, then the holder of the least
  missing health share (1189 to 1968), and takes none with too few (303, 1405). The Pollinating effect has them Occupied.
  The effect's end puts them back idle on Sylvie.
- Combat logs: a Restore Life cast removes 1001445 from two members at the cast, or from none while two flutterflies are
  idle (xkGbdm8aNDwTcgjF fight 17: 27 of 46 casts remove two, 19 none; p8VJDcBdxa7ghqG3 fight 124: 37 of 63 remove two,
  1 one, 25 none). 1001445 comes back only with a Fluttercall: Heal cast.
- Synchronized Fluttering is talent 20. Each cast of the talented players applies 1001445 to 4 players: 4,056 applications
  for 2,104 cast events in the 21 Sylvie slices (xkGbdm8aNDwTcgjF fight 17, p8VJDcBdxa7ghqG3 fight 124). A cast heals the 4
  allies nearest the target (`ClosestActorSet`, ubergraph 2083). In a party of 4 those are every living member.
- Flutterswift is talent 23: "Your Fluttercall: Heal has 100% faster tick rate for the first 12 seconds each time it begins
  healing a player." Game data (the flutterfly manager, ubergraph 437 to 770) has a tick period scaler of 0.5 for 12 s. The
  ticks are 1.5 s / Haste for 12 s, then 3 s / Haste.
- No Sylvie slice of the logs has an event of effect 1425: 1,021 "1001425 extra in engine" issues at c241934f.

## Decision

- `FluttercallHeal.Assign` begins a hasted `PeriodicEffect` of `FluttercallHeal.AssignedSeconds` (1,000,000) on the
  member. The period is longer than any fight, so a flutterfly heals until `CallAway` stops it.
- `FluttercallHeal.BasePeriod` is `Constants.HotTickPeriod`, scaled by Haste.
- `FluttercallHeal.Assign` takes the member's own flutterfly first. With every flutterfly assigned it takes the one on the
  member of the highest health share (`HighestHealthShare`).
- `FluttercallHeal.Beckon` takes idle flutterflies first, then calls away the ones on the members of the highest health
  share. With fewer free than `count` it takes none. The beckoned flutterflies stay in `_beckoned` until the end of the
  ability's wait, then count as idle.
- With `FluttercallHeal.Overcharged` true every cast is overcharged and sends one flutterfly to each living member, up to
  `Sylvie.PinkFlutterflies`. `SynchronizedFluttering.Bind` sets it and `SynchronizedFlutteringManaMultiplier`.
- `Flutterswift.Bind` sets `FluttercallHeal.FastStart` to `HotTickPeriod` / 2 for 12 s. `Assign` begins the ticks at that
  period and changes them to `BasePeriod` at its end.
- `Flutterswift.Buff` is the 12 s of fast ticks after the last Fluttercall: Heal cast, for action lists as
  `buff.flutterswift.up`. It is an internal aura with no log ID.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/FluttercallHeal.cs`: `FluttercallHeal`, `FluttercallHeal.AssignedSeconds`,
  `FluttercallHeal.Assign`, `FluttercallHeal.Beckon`, `FluttercallHeal.BasePeriod`, `FluttercallHeal.Overcharged`,
  `FluttercallHeal.FastStart`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/SynchronizedFluttering.cs`: `SynchronizedFluttering.Bind`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/Flutterswift.cs`: `Flutterswift.Bind`, `Flutterswift.Buff`
