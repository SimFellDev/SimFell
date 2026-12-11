# 0174. PatternReader derives incoming_hit lines from a whole-fight file with measured thresholds

Status: Accepted

## Context

Thorns reflects the party's own hits at a fixed amount at every difficulty: 7,155 hits in bpjNZLD3v2GJAkWB fight 2 at
difficulty 48, the first of an unmitigated 194.

The sim rolls misses, dodges and parries again.

The hits of an area cast on several members land within one server tick. WP24's cast grouping
(`tools/measure-damage-pattern.cs`) is 0.1 s, and WP24's party pulse rule makes a cast on 3 or more members an area hit.

Over the 41 whole-fight files of patch 0.5.1.0 (`tools/measure-damage-pattern.cs`, `pattern-model/defaults.txt`):

- Auto attack base amounts have a 99th percentile of 841 (51,961 landed hits). 123 of the 9,421 other landed hits on the
  tank alone have 1000 or more (5.8% of their base amount; 8 have 1500 or more). A tank buster is therefore a hit above
  nearly every auto attack.
- 5,432 gaps between casts of one source instance and ability are 2 s or less: median 0.50 s, 5,221 of them 1.5 s or
  less. A median burst is 1 cast in every line of the default list.

## Decision

- A hit is a damage event of an `enemyNPC` on a `FightParty` member within the enemy's time in combat
  (`WholeFight.ToDungeonFight`'s `enemy_contacts` and `enemy_deaths`). Time in combat of a Boss-rank creature is phase
  boss; any other is phase trash.
- Thorns (`IncomingHitTerms.ThornsAbilityId`) is left out.
- A hit's base amount is its `unmitigatedAmount` over `DifficultyLevel.Damage` (`LoggedDifficulty.Of`, ADR 0388). Misses, dodges and parries (hitType 0, 7
  and 8) count in the group's rate at the mean base amount of that ability's landed hits on the member. Crits (hitType 2)
  count in the rate and not in the amount's median. An immune hit (hitType 10) counts at its own base amount.
- School and preset come from `IncomingHitTerms.CreatureHitOf`, else `IncomingHitTerms.LogRule`: ability type 1024 is
  magic `EnemyMagicalDirect`, a physical tick `EnemyPhysicalOT`, a physical ability avoided on the member
  `EnemyPhysicalAutoAttack`, a physical ability blocked `EnemyPhysicalDirect`, any other `EnemyPhysicalArea`.
- Periodic hits are log ticks or creature hits with a period and a duration. A member's ticks of one source instance and
  ability are one application while each is within `PatternReader.TickRunGapPeriods` periods of the previous (the
  creature hit's period, else `PatternReader.DefaultTickGapSeconds`). The period is the median gap, and the duration is
  the last tick's time less the first's plus a period. Applications whose first ticks are within
  `PatternReader.CastSeconds` are one cast. `PatternGroup.Casts` counts a damage over time's applications of one source
  and time.
- Other hits of one source instance and ability within `PatternReader.CastSeconds` (0.1) of the previous are one cast.
- Cast kind, in order: `dot` for periodic hits, `auto_attack` for a creature auto attack slot, `aoe` for
  `PatternReader.AreaMembers` (3) or more members, `tank_buster` for the tank alone (the first member with role tank) with
  a mean base amount of at least `PatternReader.TankBusterBaseAmount` (1000), else `physical_hit` or `spell` by
  plurality school.
- Target: `all` for 3 or more members, `tank` for the tank alone, `random` with count 2 for the tank plus one other, else
  `not_tank` with the count of non-tank members.
- Non-periodic casts of a line each within `PatternReader.BurstGapSeconds` (2) of the previous form a burst. Auto attacks
  have none.
- `PatternReader.Read` returns the lines of the whole party whoever `playerId` is. `playerId` validates that the file has
  a member with that actor ID (an `ArgumentException` otherwise). `fight` names the file in each `PatternGroup.Fights`.

## Code

- `src/FellowshipSim.Engine/Replay/PatternReader.cs`: `PatternReader`, `PatternReader.CastSeconds`,
  `PatternReader.AreaMembers`, `PatternReader.TankBusterBaseAmount`, `PatternReader.BurstGapSeconds`,
  `PatternReader.TickRunGapPeriods`, `PatternReader.DefaultTickGapSeconds`, `PatternReader.Read`
- `src/FellowshipSim.Engine/Replay/PatternGroup.cs`: `PatternGroup.Casts`, `PatternGroup.Fights`
