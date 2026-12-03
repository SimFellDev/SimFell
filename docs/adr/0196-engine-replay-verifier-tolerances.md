# 0196. The replay verifier widens its ranges for server frames and reads the hero's own state

Status: Accepted

## Context

- A partial tick's fraction is known to about a server frame.
- A hit with overkill has its log amount cut at the enemy's health.
- The game ends auras on its next server frame.
- A cast-time ability's completion at the same moment as a cast carries the resources before the cast's own gains and
  spends. In the 15 Rime fights of patch 0.5.0.0, begincasts right after the same ability's completion took that
  completion's reading, and many differed in Anima. The completion's activation event has no resources.
- Another player's buff on the hero is an `external_aura` command, no aura of the script's. The engine can hold two
  auras with one ID: the hero's own Inspired Allegiance, and another player's with that player as its def's source.
  CwmX2Tb8GA6hyc1v fight 8 @ 20.204 to 22.205 has another player's Inspired Allegiance on the Mara player, and the Mara
  player's own from 22.205. With both counted, the engine had 1 stack against the log's 0 at 496 of 995 checks over the
  fight.

## Decision

- `ReplayVerifier` holds every comparison and every tolerance of an exact replay. `LogOutcomeSource` and `ReplayDriver`
  pass it each engine value and its log counterpart, and it reports each logged value outside the engine's range as a
  `ReplayIssue`. A new tolerance or comparison belongs in `ReplayVerifier`.
- `ReplayVerifier.HitDamageRange` widens a partial tick's range by the full tick times
  `ReplayOptions.PartialTickFractionTolerance` on each side, and lowers a hit with overkill to 0.
- `ReplayVerifier.CheckInstantOrCast` has a null `logSeconds` for a `begin_cast` the log never ends. Its issue has no
  numeric range.
- `ReplayVerifier.CheckState` takes the resource snapshot of the cast's own activation event. A log without activation
  marks gives the nearest reading of the ability.
- `CheckState` compares the log's auras with the hero's own (`ReplayVerifier.IsOwn`, a def with `SourceId` 0).
- `CheckState` matches an aura when the log shows the engine's stacks at some moment within
  `ReplayOptions.AuraToleranceSeconds`.
- `CheckState` counts an aura the engine removed within `AuraToleranceSeconds` as present.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayVerifier.cs`: `ReplayVerifier`, `ReplayVerifier.HitDamageRange`,
  `ReplayVerifier.CheckInstantOrCast`, `ReplayVerifier.CheckState`, `ReplayVerifier.IsOwn`,
  `ReplayVerifier._engineRemoved`
