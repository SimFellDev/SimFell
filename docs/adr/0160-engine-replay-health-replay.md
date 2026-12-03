# 0160. A replay follows the log's hits, heals and health on the hero

Status: Accepted

## Context

- The log writer (0x145296FB0) reads a hit's health after the hit. A heal's `hitPoints` is the health after the heal:
  the hero's next event with no hit or heal on it reads it.
- A logged crit's amount contains the enemy's crit multiplier. The engine multiplies a crit by
  `EnemyTarget.CritMultiplier`.
- Epoch Break's pause (effect 2613, a Health Override snapshot) holds the hero's health for 6 s. Each hit's `hitPoints`
  in it is the held health less the hit's amount. On Aeona's 9 slices, the heals of others in the spans read the held
  health, and with hits read as health less H, 121 of her 375 corrections were inside the spans.
- Runic Aegis's incoming damage term is on Unholy Hymn's hit modifier source tag, while the log's Runic Aegis aura is on
  the hero.
- Shadow Lord's Weakness raises only the pulses of the Shadow Lord's Aura (its modifier's source tag), at the log's aura
  stacks.
- Storm Shield's bolt reads effect 2698's x0.5. `GA_DungeonModifier_StormShield` removes it after the bolt (ubergraph
  3017, then 3645). The log has effect 2700 alone, and ends it before the bolt in about half the bolts: in Vigour's 24
  fights, 33 of 67 bolts come after the end of 1002700, each at twice the log's.
- Free dice replays one script many times on several threads and only reads it.

## Decision

- `HealthReplay` sets each other player's `PartyMember` health to the log's reading (`CommandKind.MemberHealth`) and
  follows the log's deaths and returns.
- Each logged hit on the hero goes through `SimulationContext.DealDamageTo` with the log's `unmitigatedAmount` and the
  school and preset of `IncomingHitTerms`. An exact replay's outcome is the log's (`LogOutcomeSource`); free dice rolls it.
- A heal from another caster restores the log's `LogHeal.Raw` (before overhealing), and the engine's health caps it.
  Another caster's absorb takes the log's part of each hit (`PartyMember.ExternalAbsorbs`) before the hero's own absorbs
  take theirs of the rest. The hero's gem heals and absorbs in `FollowedGemEffects` are the log's in the same way.
- `HealthReplay.Check` compares the logged health with whichever of the engine's health before or after the event is
  nearer. When more than `ReplayOptions.HealthCorrectionShare` of the log's max health apart, the replay sets the
  engine's health to the log's and counts a correction.
- `HealthReading` holds one such comparison: the log's `hitPoints` and `maxHitPoints` at a hit taken (with the absorbed
  part added back, `HitTakenPair.HealthAfter`) or at another caster's heal on the hero, against the engine's health.
  `HealthReading.Corrected` marks a correction there.
- The `ReplayDriver` calls `HealthReplay.DealNext` only after the engine's own events up to the logged time have run
  (`SimulationContext.RunUntil`). The replay's reads of the hero's auras come after them and change the order of none of
  the engine's events at that time.
- In `HealthReplay.Begin`, the Runic Aegis factor applies to Unholy Hymn's hit alone and requires the aura on the hero.
- The Shadow Lord's Weakness factor applies to `ShadowLordsWeakness.AuraAbilityId` hits alone and sums the stacks of the
  logged aura.
- `StormShield.Constants.ShieldBuffIncomingDamageMultiplier` applies only to a bolt whose logged aura
  (`StormShield.Shield.LogId`) is gone.
- `HealthReplay.Take` divides the log's unmitigated amount of a crit by the enemy's crit multiplier before dealing it.
- `HealthReplay.Paused` is true while the log has Epoch Break's pause on the hero. While paused, `HealthReplay.Take`
  computes the logged health after as hp + `HealthAmount` + max(`Overkill`, 0) in place of `HitTakenPair.HealthAfter`.
- `HealthReplay.Prepared` is built once per script. It holds each hit's school and preset, each hit's absorbed events of
  other casters' absorbs and their sum, each hit's absorbed events of every absorb, and the logged hits and heals of other
  casters in time order.

## Code

- `src/FellowshipSim.Engine/Replay/HealthReplay.cs`: `HealthReplay.DealNext`, `HealthReplay.Begin`, `HealthReplay.Take`,
  `HealthReplay.Paused`, `HealthReplay.Check`, `HealthReplay.Prepared`
- `src/FellowshipSim.Engine/Replay/HealthReading.cs`: `HealthReading`, `HealthReading.Corrected`
