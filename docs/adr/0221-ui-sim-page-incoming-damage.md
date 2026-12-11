# 0221. The Sim page keeps the incoming damage settings for every hero and writes them for a tank or healer

Status: Accepted

## Context

A tank's or a healer's sim has incoming damage: a party and a damage pattern of `incoming_hit` lines. A DPS hero's sim
has none. With no `incoming_hit` line a sim runs the built-in default list, and `incoming_hit=none` is a pattern of no
hit. The default list has no random line. A hit's name has no `,` or `=`.

## Decision

- `SimPageState.IncomingDamage` is the `incoming_damage` setting, on by default (ADR 0394). The page keeps it while a DPS
  hero shows, and a DPS hero's fight has no incoming damage (`SimSettings.FightFor`).
- `SimPageState.Party` holds the `party_member` lines. Null is none: the `StandardParty` of the hero's role when
  `IncomingDamage` is on.
- `SimPageState.MemberShares` gives a tank member's shares: its line's `DamageTaken`, else its hero's
  `TankMemberShares`. It is null for a member whose hero has none, and that member takes each hit through the
  damage-taken formula.
- `SimPageState.RemoveMember`: with no member left, the party is the hero alone.
- `SimPageState.EnemyDifficulty` is the `enemy_difficulty` setting: the game's difficulty number of a training fight's
  damage pattern.
- `SimPageState.ExternalHealingInterval` is the `external_healing_interval` setting, in seconds.
- `SimPageState.Pattern` is the damage pattern, with its `incoming_hit` lines and settings. The page keeps it and writes
  it for a tank or healer alone.
- `SimPageState.PatternList` derives from `Pattern.Hits`. Null is the built-in default list (no `incoming_hit` line), a
  non-empty list is the profile's own lines, and an empty list is none (`incoming_hit=none`).
- `SimPageState.AddHit` adds the default list's first line of the target, else its first `NotTank` line with that target
  and `Count` 1, because the default list has no random line.
- `SimPageState.RemoveHit`: removing the last line leaves a pattern of no hit (`incoming_hit=none`).
- `SimPageState.HitProblem` returns the problem of a line that does not read back (`IncomingHitLine.Parse` of `Format`)
  as the same kind. A line that reads back as another kind has the problem of its name, since that name splits the line.

## Code

- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `SimPageState.IncomingDamage`, `SimPageState.Party`,
  `SimPageState.MemberShares`, `SimPageState.RemoveMember`, `SimPageState.EnemyDifficulty`,
  `SimPageState.ExternalHealingInterval`, `SimPageState.Pattern`, `SimPageState.PatternList`, `SimPageState.AddHit`,
  `SimPageState.RemoveHit`, `SimPageState.HitProblem`
