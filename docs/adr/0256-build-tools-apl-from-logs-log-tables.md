# 0256. The apl-from-logs scripts read a logged run as the sim counts it

Status: Accepted

## Context

The `apl-from-logs` skill compares a logged player's run with a sim of the same character on the same dungeon. Three
scripts share one out dir. Each FellowshipLogs download spends points. The FellowshipLogs raw fight repeats some cast
events with `"fake": true`. A log has one damage ID for the hits of several sim sources: a Stealth cast and a clone's
hits have one ID.

## Decision

- `prepare.cs` runs once per fight: `dotnet run .claude/skills/apl-from-logs/prepare.cs -- <report link> [<player id or
  name>] <out dir>`. The link names the fight (`?fight=N`) and may name the player (`&source=N`). It writes `fight.json`
  (report, fight, player, hero, raw fight path), `dungeon-fight.json` (enemy deaths and the first tank's contacts with
  each enemy), `dungeon.simc` (dungeon lines) and `character.simc` (character lines, no action list). Its credentials
  are `FELLOWSHIPLOGS_CLIENT_ID` and `FELLOWSHIPLOGS_CLIENT_SECRET`, from the environment or the `simfell` user secrets.
- `log-tables.cs` reads the out dir of `prepare.cs`: `dotnet run .claude/skills/apl-from-logs/log-tables.cs -- <out dir>`.
  It writes `log-tables.txt` (the tables), `log-casts.txt` (every cast in order with resources, enemies alive and hit,
  target health and target) and `log.json` (each damage ID's damage, hits and crits, and each ability's casts, for
  `compare.cs`).
- An enemy instance is in combat from its first contact with the run's first tank or the player until its death. An
  enemy with no death is in combat until its last contact.
- `log-tables.cs` skips every cast event with `"fake": true`.
- The enemies hit by a cast are the distinct enemies its ability ID hits from 0.05 s before the cast to 0.3 s after it.
- `compare.cs` compares damage by damage ID. The sim's sources of one ID are summed into one row, as the log has them.

## Code

- `.claude/skills/apl-from-logs/prepare.cs`
- `.claude/skills/apl-from-logs/log-tables.cs`: `Alive`, `EnemiesHit`
- `.claude/skills/apl-from-logs/compare.cs`
