# 0166. Blocked, mitigated, unblocked and dealt amounts of a log hit

Status: Accepted

## Context

The engine has no blocks and no enemy damage reduction. A log hit has `amount`, `absorbed`, `blocked` (hit type 4) and
`mitigated`. The log's `mitigated` includes the block: on a blocked hit it is the blocked part plus 1 (Fc8v6yWxD14GQMnV
fight 19 @ 32.008: blocked 29,604, mitigated 29,605). Amount plus mitigated is the log's unmitigated amount.

In gd6ByNrf81jc9aWw fight 3 (Silken Hollow), 1,104 of the Mara player's 16,995 hits have 45% to 55% mitigated with no
block, on every enemy hit at 260 to 280 s, 300 to 320 s, 360 to 380 s and 420 to 440 s. The engine's hits there match
amount plus the mitigated part. In those windows, Amethyst Splinter and Vexira's Venom ticks from a crit's damage over
time match a share of the hit's damage after the enemy's damage reduction (1.000 and 1.001 over the fight), and are 0.944
and 0.952 of a share of the damage before it.

On an enemy with a damage taken reduction from `PartyBuffs` (Greed's Embrace), the engine's hit already has the
reduction (pWmcV42K39GHTLQX fight 23 @ 41061874: amount 1,022, mitigated 4,087).

## Decision

- `LogDamage.Blocked` is the damage the enemy's block took off the hit.
- `LogDamage.Mitigated` is the log's `mitigated`: the damage the enemy's damage reduction took off the hit, the block
  included.
- `LogDamage.UnblockedAmount` is the hit's damage before absorbs, the block and the enemy's damage reduction. The
  engine's hit is compared with it. On an enemy with a damage taken reduction from `PartyBuffs`, the script has no
  mitigated part.
- `ReplayReportWriter.DamageTotals` compares `ReplayResult.EngineTotalDamage` with the sum of the log hits'
  `UnblockedAmount`. The replay deals damage before absorbs and blocks, so the log side is the amount before absorbs and
  blocks too.
- `LogDamage.DealtAmount` is the damage an exact replay's hit deals: the hit's damage before absorbs and the block,
  after the enemy's damage reduction. A crit's damage over time reads it.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScript.cs`: `LogDamage.Blocked`, `LogDamage.Mitigated`,
  `LogDamage.UnblockedAmount`, `LogDamage.DealtAmount`
- `src/FellowshipSim.Engine/Replay/ReplayReportWriter.cs`: `ReplayReportWriter.DamageTotals`
