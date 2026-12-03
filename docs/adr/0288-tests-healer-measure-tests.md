# 0288. HealerDeathMeasureTests and HealerOutputTests read a healer's log and sim side by side

Status: Accepted

## Context

- A party member's damage taken has auras from other sources: Storm Shield, Martial Command and Grand Melee. The sim's
  healer puts on a member every aura of the replay's party buffs and of a healer hero's classes (abilities, talents,
  legendaries) that changes the damage a member takes.
- A logged hit with `absorbed` 0 has an `amount` equal to the damage after mitigation.
- The log has no revive event. A dead member's next event as a source (`cast`, `damage`, `heal` or `begincast`) is its
  return.
- `MonteCarloSimulator` gives each worker one hero for every fight it runs.
- The party of a sim is made after the fight begins.
- A killing hit raises its result event after the death.
- A shield's absorbs belong to its casting ability in the sim and to its absorb effect in the log.

## Decision

- `HealerDeathMeasureTests.ModelledAuras` is `MemberDamageTakenAuras.All`.
- `HealerDeathMeasureTests.Auras_On_The_Members_At_The_Enemies_Hits` counts a hit with `absorbed` 0 under its own
  "no absorb" rows, with no reading of the absorbs.
- `HealerDeathMeasureTests.LogFight.Read` ends a dead member's `DeadSeconds` at its next event as a source.
- `HealerDeathMeasureTests.SimFight.Run` adds each cast of the hero's `OnCastCompleted` to the fight in progress (the
  variable `current`). `FightBegun` schedules `Attach` at `SimTime.Zero`, so the members are read at the fight's first
  event. A death entry with an empty `Ability` takes the hit's ability name when the member is dead and the death time
  equals the hit time.
- `HealerOutputTests.A_Healers_Output_Beside_The_Logged_Players` runs with `HEALER_OUTPUT=1`, over `HEALER_OUTPUT_FIGHTS`
  slices (default 40), and writes data/research/tank-healer/pattern-model/healer-output.txt.
  - The log side is the logged player's events: `heal` (`amount`, `overheal`), its shields' `absorb` at `applybuff` and
    `refreshbuff`, `absorbed` events, `cast` events that are not fake, mana in its events' `sourceResources`, the members'
    `death` events and its `damage` on the enemies.
  - The sim side is a dungeon sim of each `PatternFidelityTests.Slices` slice with the logged character, the hero's default
    action list, the log's party and dungeon and the fight's pattern, with deaths; and a 300 s training fight on the default
    list with the first slice's character and the standard party.
  - The ability rows are the abilities with 5% or more of either side's healing and absorbs used.
  - The two sides' absorbs used compare as one total.

## Code

- `tests/FellowshipSim.Tests/HealerDeathMeasureTests.cs`: `HealerDeathMeasureTests.ModelledAuras`,
  `HealerDeathMeasureTests.Auras_On_The_Members_At_The_Enemies_Hits`, `HealerDeathMeasureTests.LogFight.Read`,
  `HealerDeathMeasureTests.SimFight.Run`
- `tests/FellowshipSim.Tests/HealerOutputTests.cs`: `HealerOutputTests.A_Healers_Output_Beside_The_Logged_Players`
- `src/FellowshipSim.Engine/Replay/MemberDamageTakenAuras.cs`: `MemberDamageTakenAuras.All`
