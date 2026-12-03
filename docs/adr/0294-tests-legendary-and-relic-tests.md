# 0294. Legendary and relic tests wear the item on a bare hero with an inert power

Status: Accepted

## Context

- Every legendary item has three stats, whatever its power: Strand of Eternity (+10% cooldown recovery, effect 3087), Mote
  of Creation (+10% Main Stat, effect 3085) and Blood of the Undying (+10% health, effect 3366). The game data lists all
  three on each legendary item: head 5899, chest 5898 and legs 5900.
- A hero wears one legendary at a time in the current game (per the user), so the stats never stack.
- These legendaries act through something the bare hero never sets off in the tests:
  - Rime's Undulating Spirit (chest), through Winter's Blessing;
  - Ardeos's Explosivo (chest), through Apocalypse and Fire Ball;
  - Elarion's Starstriker's Ascent (chest), through a Spirit Refund, and the bare hero has no Spirit;
  - Gunde's Bloody Mess (head), through Grim Carve;
  - Mara's Drenched in Blood (chest), through a Spirit Refund;
  - Tariq's Slayer's Mosh (head), through Leap Smash.
- A relic acts through what the hero casts, not through named abilities.
- A second ultimate while Drakheim's Absolution is up gives it a second stack. Per the user this is rare, since it takes
  100 Spirit Points twice within 20 seconds, and it happens in normal play.
- Covetous Greed raises gem power by 25%, rounded down, in either relic slot: 1000 is 1250 and 350 is 437. Combat logs:
  350 Topaz power is 437.

## Decision

- `LegendaryStatsTests.InertLegendary` gives each hero the legendary above, so the three stats alone show.
- Each relic test wears the relic on a bare hero. Its effect test runs over every hero, and its detail tests run on Rime.
  Every resource is filled before a cast, so any ability can be cast, and procs are forced.
- `RelicAccursedTrophy` expects a second stack of Drakheim's Absolution from a second ultimate within its duration.
- `RelicCovetousGreed` expects 1000 gem power at 1250 and 350 at 437, in either relic slot.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Legendaries/LegendaryStatsTests.cs`: `LegendaryStatsTests.InertLegendary`
- `tests/FellowshipSim.Tests/Functional/Gear/Relics/RelicAccursedTrophy.cs`: `RelicAccursedTrophy`
- `tests/FellowshipSim.Tests/Functional/Gear/Relics/RelicCovetousGreed.cs`: `RelicCovetousGreed`
