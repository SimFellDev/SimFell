# 0295. Log evidence tests read the combat log's fields and measure the engine against them

Status: Accepted

## Context

- An Emerald Judgement spike lands with the hit that rolled it. A log spike is therefore a roll within a server frame of
  it.
- In the combat log's `hitType`, 8 is a parry and 10 an immune hit. Neither, nor a miss or a dodge, is a hit that can
  crit.
- The combat log's facing is in hundredths of a radian.
- A tank faces what it tanks. Under the log's angle convention the auto attacks on the tanks (Helena, Meiko, Xavian) are
  near +1 on the facing dot.
- Entropic Burst is effect 2819, logged as 1002819. A log tick's stack is the `stack` of the Aeona's latest
  `applydebuffstack` of 1002819 on the enemy, 1 after an `applydebuff`, and the same after a `refreshdebuff`. An
  eruption's enemies are the application lines of 1002819 within 5 ms of the latest one on the enemy, N of them, and its
  falloff is sqrt(5/N). The enemies of one eruption share its source values and falloff.
- Over the Aeona slices of the current patch, the engine's tick at the log's falloff over the log's tick has a median of
  0.9963. At each stack, in eruptions reaching enemies at two stacks or more, the tick over the median of its eruption's
  ticks has its median within 2% of 1 (0.9963 to 1.0019).
- With the eruption's enemies from the replay's nearest group of 1002819 hits, the engine's stack is the log's on 44,127
  ticks (24,450 of 24,990 at stack 1, 271 of 385 at stack 9). With them from the log's application lines
  (`LoggedApplications`) it is 49,761. Adrenaline Rush on non-crit direct hits and heals alone
  (GA_GemBonus_HastePercentageBonusWhenTargettingUnhealthyTargetMedium's exact wait, the child tags of sender
  0x1452E4900) moves the haste, and the count is 49,634.
- Epoch Break's pause (effect 1002613, a Health Override snapshot) holds the player's health. A hit under it has
  `hitPoints` equal to the held health less the hit's `amount`. `hitPoints + amount` is the health the heal before it in
  the span reads on 114 of 169 hits (within 1% of max health). Reading a hit under the pause as `hitPoints + amount` takes
  Aeona's corrections from 375 to 324.
- Ruby's Essence of the Conqueror (effects 1951 and 1952) raises damage, healing and absorbs. Luminous Barrier's log
  amount over the engine's is 1.003 under 1951 and 0.998 without it in VTghN4MvYn73PW9k fight 1, and 1.011 under 1952 and
  1.008 without it in 7Zmfx9gq6HjvThzc fight 2.

## Decision

- `EmeraldJudgementEvidenceTests` checks that a log spike proves a roll within a server frame of it.
- `EnemyCritLogTests` skips hit types `ReplayScriptBuilder.HitTypeMiss`, `ReplayScriptBuilder.HitTypeDodge`, 8 and 10,
  divides the log's facing by 100 for the angle, and picks the angle convention under which the tanks' auto attacks are
  near +1.
- `EntropicBurstLogTests` reads each paired full tick at the log's stack, compares the ticks at the engine's stack, and
  expects 49,634 of them, an overall median in 0.98 to 1.02, and each stack's median in 0.98 to 1.02.
- `EpochBreakPauseLogTests` checks `hitPoints + amount` against the health of the heal before it in the pause.
- `EssenceOfTheConquerorTests` expects Greater Heal and Luminous Barrier times 1.05 under node 4 and 1.15 under node 9.

## Code

- `tests/FellowshipSim.Tests/EmeraldJudgementEvidenceTests.cs`: `EmeraldJudgementEvidenceTests`
- `tests/FellowshipSim.Tests/EnemyCritLogTests.cs`: `EnemyCritLogTests`
- `tests/FellowshipSim.Tests/EntropicBurstLogTests.cs`: `EntropicBurstLogTests.Each_Tick_Is_The_Logs_Stack_Count_Times_One_Stack`
- `tests/FellowshipSim.Tests/EpochBreakPauseLogTests.cs`: `EpochBreakPauseLogTests.A_Hit_Under_The_Pause_Reads_The_Held_Health`
- `tests/FellowshipSim.Tests/EssenceOfTheConquerorTests.cs`: `EssenceOfTheConquerorTests.The_Essence_Multiplies_Heals_And_Absorbs`
