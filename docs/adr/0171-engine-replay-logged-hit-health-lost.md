# 0171. A logged hit's health lost comes from its amount, absorbed and absorb pool left

Status: Accepted

## Context

The log's hit fields come from the log writer 0x145296FB0 (data/research/tank-healer/absorb-driver/answer.md):

- `absorbed` is the absorbed damage A plus the hooks' parts.
- `amount` is clamp(H + A - the absorb pool left, 0, health - min health). H is the health lost: in driver 0x14508F330 (build
  27271866), H = max(round(T x DamageMitigationScale) - A, 0), less the hooks' parts. A is the absorbs' part of the scaled
  hit.
- With an absorb pool left above 0 (`LogHitTaken.AbsorbLeft`) the absorbs took the whole hit and H is 0. With none left,
  H is amount + overkill - A.
- The logged `hitPoints` is the health before the hit less `amount`. With no absorb pool left, `amount` has the absorbed
  part in it, so `hitPoints` is that part below the health.
- An immune hit (`RawHitType.Immune`) has an H and an A of 0. Its `absorbed` is the part The Mountain's Ancestral
  Intervention took off: 28,227 of 28,227 in 6MzG2Ffjq1Hb7ZcL fight 6 at 4,151,381, with no `absorbed` event and an absorb
  pool of 0 before the hit.
- The hooks' parts are the hit's logged `absorbed` parts after the absorbs: Aura of Deferred Fate's Stagger (1002739) and
  Aura of Solace's transfer (1002666).

The log's `amount` has the absorbed part in it. Over the 41 whole-fight files of 0.5.1.0, the 11,574 absorbed hits with
no pool left have an `amount` of 0.982 of the unabsorbed rate of their member and ability, and `amount` + `absorbed` of
1.499. The 48,092 with a pool left have an `absorbed` of 0.948 of it (`PartyTermMeasureTests`,
pattern-model/party-terms.txt).

## Decision

- `HitTakenPair` computes H from the log's fields with `HitTakenPair.HookParts` as the hooks' parts.
- `HitTakenPair.HealthAfter` is the logged `hitPoints` with `amount` + `overkill` added back and H taken off.
- `HitTakenPair.LogAbsorbed` is the log's `absorbed`, and 0 for an immune hit. The replay deals an immune hit at 0, with
  the log's `unmitigatedAmount` as its mitigated amount, so the hero's absorbs and health stay as they are.
- `LoggedHit` is one enemy hit on a party member counted by `PatternReader.Hits`. `LoggedHit.Counted` is the amount the
  hit counts at: an avoided hit counts at the mean of its ability's landed hits on its member.
- `LoggedHit.BeforeAbsorbs` is the hit after the member's mitigation and before every absorb and heal: `HealthLost` +
  `absorbed`, and 0 for an avoided or an immune hit.
- `LoggedHit.HealthLost` and `LoggedHit.HealthLostOf` are 0 with an absorb pool left after the hit, else
  max(`amount` - `absorbed`, 0). `LoggedHit.HealthLost` is 0 for an immune hit.

## Code

- `src/FellowshipSim.Engine/Replay/HitTakenPair.cs`: `HitTakenPair.HookParts`, `HitTakenPair.HealthAfter`,
  `HitTakenPair.LogAbsorbed`, `HitTakenPair.LogAfterMitigation`
- `src/FellowshipSim.Engine/Replay/HealthReplay.cs`: `HealthReplay.Take`, `HealthReplay.TakeFromPlayer`
- `src/FellowshipSim.Engine/Replay/LoggedHit.cs`: `LoggedHit.Counted`, `LoggedHit.BeforeAbsorbs`, `LoggedHit.HealthLost`,
  `LoggedHit.HealthLostOf`
