# 0034. A sim's report values are means per fight over the tally's seconds and sampled fights

Status: Accepted

## Context

`FightRecorder.Tally` adds up a thread's fights, and the run's report comes from the merged tallies. A dungeon's fights
end before its time limit, and the seconds after the longest fight's end are all 0. The first fights of a run by seed
are the sampled fights.

## Decision

Report values:

- `AbilityReport.Damage`, `Casts` and `Hits` are means per fight. `Casts` is 0 for procs and other hits that no cast of
  their own starts. `CritChance` is the hits' mean chance to crit, steadier than the crits rolled. `Id` is the damage log
  ID of the source's first hit: an ability's ID, or an effect's ID + 1,000,000. `Group` is the ability a source belongs
  to when its hits have another name (Hammer Storm for Thunder Call: Hammer Storm). `FightRecorder.SourceTally.Group`
  holds it.
- `BuffReport.Uptime` and `AtMaxStacks` are shares of the fight, a debuff's per target. `Applications` (each start) and
  `Refreshes` (each reapplication while up) are means per fight. `AverageDuration`, `AverageStacks` (while up) and
  `AverageGap` (end to next start) are in seconds. `LogId` is the aura's log ID: an effect's ID + 1,000,000, and 0 for an
  engine-internal aura. `Spans` are the up times in the typical fight as start and end seconds in turn, a debuff's across
  all targets.
- `DamageTakenReport.Mitigated` includes `Blocked`.
- `DeathCauseReport` has the hero's deaths a fight from one enemy ability's hit. A death with no hit (a death the log has)
  is the row `DeathCauseReport.NoHitName` with ID 0.
- `DeathReport` is one death of a party member in a sim's typical fight: time in seconds into the fight, member name, and
  the name and ID of the enemy ability whose hit killed it. A death with no hit has `DeathCauseReport.NoHitName` and ID 0.

Tallies:

- `FightRecorder.BandFights`: the first 1000 fights of a run, by seed, keep their damage per second for the 5th to 95th
  percentile band.
- `FightRecorder.Tally.AddFight` adds the damage of each second up to the fight's end, and the band keeps only those
  seconds.
- `FightRecorder.Tally.ToTotals` leaves out the seconds after the longest fight's end, so a dungeon's chunk is as long as
  its fights and not its time limit.
- `FightRecorder.Tally.Timeline` uses the seconds up to the longest fight's end, because a dungeon's fights end before its
  time limit.
- `FightRecorder.Tally.Abilities` lists each source by most damage first, with means per fight. An ability whose hits
  all have other names is listed with its casts and no damage, for the sources belonging to it.
- `FightRecorder.Tally.Buffs` orders buffs before debuffs, longest up first. It omits an aura up the whole of every fight
  from a single application (a passive), and an engine-internal aura with no log ID, such as a marker on a target.
- `FightRecorder.Tally.Buffs` computes a debuff's uptime over the time each enemy was in combat (`TargetSeconds`), and a
  buff's over the fight length.
- `FightRecorder.Tally.HealthTimeline` has the hero's health share at the start of each second over the sampled fights
  still going then, as the mean and the 10th percentile. A fight at full health throughout has 1 at each second. The
  timeline is null when the hero's health never changed.
- `FightRecorder.Tally.Typical` is the sampled fight with damage nearest the mean, the first such by seed.

## Code

- `src/FellowshipSim.Core/Engine/AbilityReport.cs`: `AbilityReport`
- `src/FellowshipSim.Core/Engine/BuffReport.cs`: `BuffReport`
- `src/FellowshipSim.Core/Engine/DamageTakenReport.cs`: `DamageTakenReport`
- `src/FellowshipSim.Core/Engine/DeathCauseReport.cs`: `DeathCauseReport.NoHitName`
- `src/FellowshipSim.Core/Engine/DeathReport.cs`: `DeathReport`
- `src/FellowshipSim.Core/Engine/FightRecorder.cs`: `FightRecorder.BandFights`, `FightRecorder.SourceTally.Group`,
  `FightRecorder.Tally.AddFight`, `ToTotals`, `Timeline`, `Abilities`, `Buffs`, `HealthTimeline`, `Typical`
