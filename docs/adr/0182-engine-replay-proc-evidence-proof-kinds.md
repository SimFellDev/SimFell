# 0182. A replay answers each proc roll from the proof ProcEvidence names in the log

Status: Accepted

## Context

A replay rolls each engine proc by its `ProcKey`. The log has no proc event, so a proc shows only as an aura, a hit, a
stack change or a resource rise that follows the roll.

- A projectile's travel puts a proc's hit after its roll.
- The log rounds spacing to whole server frames.
- A new debuff can be given several stacks at once, as several aura gains in one millisecond on one enemy.
- Venomous Delight adds `VenomousDelight.Constants.EnergyAdded` Energy at once. Between neighbouring readings in the 23
  Mara fights of data/fights, regeneration and a cast's cost aside, jumps of one gain occur with the talent and not
  without it. Jumps of two gains are rare and jumps of three rarer.
- In the same 23 Mara fights the rises above regeneration with Venomous Delight are nearly all within readings at most
  1.5 s apart, and none occur with no talent.

## Decision

- `ProcEvidence.All` maps each engine proc by `ProcKey` to the combat-log aura or hit that proves it. A replay answers a
  proc roll as procced only when that evidence follows the roll. A proc missing from `ProcEvidence.All` counts as not
  procced and is reported, so every new engine proc needs an entry.
- `Evidence` fields:
  - `LogId` is the aura or hit proving the proc. It may follow the roll by up to `DelaySeconds`, and not before
    `MinDelaySeconds`.
  - `StackJump`: the proof is that debuff on the proc's enemy gaining that many stacks at once.
  - `FollowingHits`, `FollowingSpacingSeconds`, `FollowingSlackSeconds`: the proc deals that many further hits with the
    ID, that far apart. The slack covers the log's rounding to whole server frames. Those hits belong to the proc and
    prove no other.
  - `Resource`, `ResourceGain`, `ResourceRegen`, `ResourceSpent`, `ResourceGainsAtOnce`: the proof is the resource
    jumping by `ResourceGain` between two log readings around the roll, beyond regeneration per second and the cost of a
    cast reading's ability, up to `ResourceGainsAtOnce` gains per jump.
  - `HitTypes`: only a hit of those log hit types proves the proc, for example 22, a grievous crit, for a proc taking
    crit chance past full.
  - `StackLossLogId`, `StackLoss`: a hit proves only when that debuff on the hit's enemy loses a stack in the same server
    frame (true) or keeps it (false).
  - `ReservesHit`: the proc deals that hit itself on its enemy alone. The engine's next hit with the ID on that enemy
    matches the proof, and hits on other enemies in the same server frame prove other procs.
  - `NotCausedByAbilityId`: an aura gain the log attributes to that ability is that ability's own grant and no proof.
  - `EnemyDebuffApplied`: the proof is the player's debuff applied or refreshed on the proc's enemy.
  - `AnyEnemy`: a hit on any enemy proves, beyond the proc's own enemy.
  - `QuietBeforeSeconds`: a hit proves only when no other hit with the ID landed that long before it. The hit is then
    the first hit of a chain and no bounce.
  - `EachHitProves`: each hit with the ID proves one proc, so hits in one server frame are as many procs.
  - `StrikesProofEnemy`: the proof's enemy is the proc's next target choice for the ID at the roll's moment
    (`LogOutcomeSource.ChooseTarget`).
- Venomous Delight's proof is a resource rise with `ResourceGainsAtOnce` 2: one jump is proof of two procs at most.
- `ResourceEvidenceWindowSeconds` is 1.5.
- `ProcEvidence.Times` returns every proof of an evidence in the log as `LogOutcomeSource.RollProc` reads it: its time
  and, for a proof on an enemy, that enemy. A resource rise is at its first reading. A hit proof is the first hit of each
  group of hits in one server frame, with the hits that follow it. With `EachHitProves` every hit is a proof.
- For a `StackJump`, aura gains in one millisecond on one enemy add up, and `StackJump` compares the summed stacks.
- `ResourceRises` returns the rises of the evidence's resource between neighbouring readings at most
  `ResourceEvidenceWindowSeconds` apart that can hold a gain. A reading at the resource's maximum starts no rise.
- `ResourceRise` is one rise of a resource between two of the log's readings. A reading at a cast counts the cast's cost
  back (`FromCast`).

## Code

- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`: `ProcEvidence.All`, `ProcEvidence.Evidence`,
  `ProcEvidence.ResourceEvidenceWindowSeconds`, `ProcEvidence.Times`, `ProcEvidence.ResourceRises`,
  `ProcEvidence.ResourceGains`, `ProcEvidence.ResourceRise`
