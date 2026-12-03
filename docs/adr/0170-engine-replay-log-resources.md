# 0170. LogResources lists each hero's logged resources with their type, scale and tolerance

Status: Accepted

## Context

A replay compares the engine's resources with the log's before every cast. Combat logs report each resource by a resource
type number, most in hundredths. Some resources carry over from earlier pulls of the dungeon. Some have a maximum that
changes during the fight. Some regenerate or tick between the engine's ticks, and some the log rounds.

Log evidence:

- Mara's Energy: in 23 Mara fights of `data/fights` most checks below the maximum are within 3.0.
- Sylvie's Mana: 144000 at 1440 (xkGbdm8aNDwTcgjF fight 17, p8VJDcBdxa7ghqG3 fight 124).
- Vigour's Mana and Radiant Runes: 144000 of 144000 and 300 of 600 at the first cast (1cAfr4DvZKzMqV76 fight 10).
- Aeona's Mana and Chrona: 144000 and 10000 at most (PFtrX9RZJxmv1QfT fight 2).
- Helena's Toughness: the tier of a hit's reduction is that of the higher of the hit's reading and the reading before it
  (`HelenaToughnessTierLogTests`).

## Decision

`LogResources.All` has one `LogResources.LogResource` for each compared resource. A resource with no entry is not
compared, so a new hero's resources go into `LogResources.All` with the hero.

`LogResource` fields:

- `LogResourceType`: the log's resource type number.
- `Scale`: converts a log value to engine units.
- `Tolerance`: the most the engine may differ before the replay reports it.
- `StartsFromLog`: the resource starts at the log's first reading, for a resource carried over from earlier pulls.
- `ShareOfMaximum`: the log's amount is a share of the log's maximum, and the engine amount is that share of the engine's
  maximum, for a maximum that changes during the fight.
- `AtHitsTaken`, with `ShareOfMaximum`: the replay also takes the log's share before each hit taken
  (`LogHitTaken.ResourceShare`).

Entries:

| Hero | Resource | Type | Scale | Tolerance | Starts from log | Share of maximum | Reason for the tolerance |
| --- | --- | --- | --- | --- | --- | --- | --- |
| every hero | Spirit Points | 4 | 0.01 | 2.0 | yes | | |
| Rime | Anima | 2 | 0.01 | 0.99 | | | the log rounds it |
| Rime | Winter Orbs | 5 | 0.01 | | | | |
| Ardeos | Cinders | 2 | 0.01 | 1.0 | | | |
| Mara | Energy | 2 | 0.01 | 3.0 | yes | | the 23 Mara fights above |
| Mara | Combo Points | 3 | 0.01 | | yes | | |
| Tariq | Fury | 2 | | 2.0 | yes | yes, the maximum follows Strength | Bloodline and Ride the Lightning tick between readings |
| Elarion | Focus | 2 | 0.01 | 3.0 | yes | | Focus regenerates between the engine's ticks |
| Xavian | Mana | 1 | 0.01 | 3.0 | yes | | Mana regenerates between the engine's ticks |
| Sylvie | Mana | 1 | 0.01 | 3.0 | yes | | Mana regenerates between the engine's ticks |
| Helena | Toughness | 3 | | 1.0 | yes | yes, with `AtHitsTaken`; the maximum follows Strength and the secondary stats, amount and maximum in hundredths | |
| Vigour | Mana | 1 | 0.01 | 3.0 | yes | | Mana regenerates between the engine's ticks |
| Vigour | Radiant Runes | 2 | 0.01 | 0.1 | yes | | runes come in parts of a rune |
| Aeona | Mana | 1 | 0.01 | 3.0 | yes | | Mana regenerates between the engine's ticks |
| Aeona | Chrona | 2 | 0.01 | 1.0 | yes | | |

Helena's Toughness takes the log's share before each cast and before each hit taken.

## Code

- `src/FellowshipSim.Engine/Replay/LogResources.cs`: `LogResources`, `LogResources.LogResource`,
  `LogResources.LogResource.EngineAmount`, `LogResources.All`
