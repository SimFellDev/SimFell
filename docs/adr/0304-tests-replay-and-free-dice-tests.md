# 0304. Replay and free dice tests expect the log's ticks, targets and counts

Status: Accepted

## Context

- The replay's tick time tolerance is one server frame. A tick 20 ms from its predicted time is within it.
- In a replay the period timer's next period runs from the moved tick. Each tick is due one hasted period after the log
  tick before it.
- A multi-target hit strikes the enemies of the log's group for its damage ID (`HitLedger.ClaimGroup`). The Vehement's
  eruption lands with Time Shard: 0.2 s after the cast in the log, and at the cast in free dice. In 3ZFzwxmn4JaYqR12
  fight 3 at 43.322 the cast's window of engaged enemies holds 6 of the eruption's 23. The log has 231 eruption hits.
- A Time Shard with no log hit on its target hits nothing in free dice, as in an exact replay
  (`ReplayOptions.UnmatchedHitsMissIds`). A hit at an enemy that dies in the log before the hit's travel hits nothing
  too: in WcTBrQNX46m9axqP fight 7 at 87.646 the enemy dies 0.467 s after the cast. Each Time Shard hit moves The
  Vehement's counter on by one. The log has 165 Time Shard hits and 316 eruption hits.
- A Grand Design's Soulbrand brands the first 4 of the enemies the outcome source keeps. Free dice keeps the log's enemies
  of the cast. YFXWfABdbaMRPV6Q fight 6 has 1,908 brand ticks and 157 remnant hits in the log.
- With expected outcomes dealt, a hit's crit chance is capped at 1.

## Decision

- `ExactReplayTests` expects no verifier issue for ticks 20 ms from their predictions.
- `ExactReplayTests.A_Damage_Over_Time_Tick_Fires_At_Its_Reserved_Log_Tick` places each log tick 20 ms after one hasted
  period from the log tick before it.
- `FreeDiceTargetTests.Vehement_Eruptions_Strike_The_Logged_Enemies` expects 231 eruption hits in one free dice run.
- `FreeDiceTargetTests.Time_Shards_The_Log_Shows_Landing_Nowhere_Count_Nothing` expects 165 Time Shard hits and 316
  eruption hits.
- `FreeDiceTargetTests.Grand_Design_Soulbrands_Brand_The_Logged_Enemies` expects the log's 157 remnant hits.
- `FrostweaversWrathTests` expects the first spike of a Talon Strike with the stack to exceed the spike without it, and
  the other spikes to equal those without it.

## Code

- `tests/FellowshipSim.Tests/ExactReplayTests.cs`: `ExactReplayTests.A_Damage_Over_Time_Tick_Fires_At_Its_Reserved_Log_Tick`
- `tests/FellowshipSim.Tests/FreeDiceTargetTests.cs`: `FreeDiceTargetTests.Vehement_Eruptions_Strike_The_Logged_Enemies`,
  `FreeDiceTargetTests.Time_Shards_The_Log_Shows_Landing_Nowhere_Count_Nothing`,
  `FreeDiceTargetTests.Grand_Design_Soulbrands_Brand_The_Logged_Enemies`
- `tests/FellowshipSim.Tests/FrostweaversWrathTests.cs`: `FrostweaversWrathTests`
