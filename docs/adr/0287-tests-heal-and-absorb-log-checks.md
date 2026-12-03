# 0287. Heal and absorb log tests compare the engine's heals and absorbs with the combat logs' events

Status: Accepted

## Context

- An absorb's pool falls by part x consumption scaler x crit factor in a hit, and the crit factor is 1 or 0.5. A hit's
  pool fall over part x scaler is therefore 1 or 0.5, in the log (the pool before less the pool after) and in the engine
  (its absorb's amount before and after the hit).
- With the absorb crit on dice, about half the hits agreed: Helena's Barrier and The Dragon's Embrace 678 of 1,230, in
  the diagnostic `data/research/tank-healer/hit-absorbs/Helena-split2.txt`.
- 1cAfr4DvZKzMqV76 fight 10 at 20,478,621 ms, player 107: Luminous Barrier 4,894 and Solar Shield 4,894, both scaler
  0.5. The pool falls from 17,353 to 12,458, a fall with no crit.
- The compared and agreeing counts of Helena, Vigour and Sylvie changed when Martial Initiative came at the weapon
  ability's commit and the crit sigils took heal crits. The pools and the hits compared change with the Main Stat and the
  crit rating.
- A `refreshbuff` has no `absorb` amount. Only an `applybuff` has the amount of an application.
- Brilliant Flare (ability 1860) and Solar Shield (effect 2551, log ID 1002551) scale with Strength and Expertise. The
  `combatantinfo` `expertise` rating leaves out the Emerald node Tactician's Accumen. Two Solar Shields are outside 1%
  with no explanation: 1.045 of the expected absorb in b649dhNptyW132Tm fight 5 (the build of qrdKLXWa4yR81gHk fight 2,
  whose 3 shields are within 1%) and 1.023 in Fc8v6yWxD14GQMnV fight 19. The per-file counts are for the 20 files with a
  Xavian.
- The Dragon's absorb (effect 2854, log ID 1002854) triggers on Hidden Trail for Sylvie and on Levitate for Vigour, with a
  share of 0.10 of max health (`Hero.PerkRow`). Sylvie has 62 of 91 within over the 26 slices of patch 0.5.1.0, and 52 of
  72 over earlier slices. Each of the 20 others of those 72 is late in a fight, with the engine's absorb 5% and then 10% above the
  log's: GbPp3nTCNVyrzxhK fights 17 and 26, HrNZ6wQfFKGxybDR fight 1 and XQHxvNmwRp8TcMJG fight 3. Vigour has 2 of 2.

## Decision

- `AbsorbCritReadingTests` counts a hit with one absorb of the hero's alone in its absorbed events, paired as the replay
  pairs them, with the log's pool left above 0 after it and after the hit before, and with no absorb event on the hero
  between the two. A hit whose log fall is neither 1 nor 0.5 of part x scaler is out of the count.
  `The_Exact_Replay_Has_The_Logs_Absorb_Crits` has each hero's compared and agreeing counts.
- `AbsorbCritReadingTests` has the 1cAfr4DvZKzMqV76 fight 10 hit as a case with no crit on either absorb.
- `AbsorbRowPairingTests` checks the measure's absorbs row of Helena's barrier (effect 2229) over the Helena slices of
  data/fights. The engine's applied amount counts the applications at the log's `applybuff` events alone, and the
  calibration is within 0.98 to 1.02.
- `BrilliantFlareLogTests` compares Xavian's heal and absorb for each Xavian of a whole-fight file in data/fights.
  Strength is the player's `combatantinfo` `strength`. Expertise is the `combatantinfo` `expertise` rating through
  `StatDiminishingReturns.FromRating`, plus the `ExpertiseBonus` of Tactician's Accumen, the Emerald node with `Slot` 4
  (`Emerald.AllNodes`), at the highest rank the player's `emerald` power reaches (`BrilliantFlareLogTests.Expertise`). An
  event is compared only with no aura on Xavian of an effect with a modifier of a source attribute of the heal or absorb
  (Strength, PrimaryAttribute, PrimaryAttributeMultiplier, PrimaryAttributeFlatBonus, Expertise, ExpertiseRating,
  HealScale, OutgoingAbsorptionMultiplier), Solar Shield's own effect 2551 aside, and no aura on the target of an effect
  with a modifier of IncomingHealMultiplier, IncomingHealSign or IncomingAbsorptionMultiplier. The auras are matched by
  log ID against the effects of `codex-export/entities.jsonl`. Each non-crit Brilliant Flare's amount + overheal is
  within the spread, +-10%, of 7.52 x Strength x (1 + Expertise). Each Solar Shield `applybuff`'s absorb is within 1% of
  22.998 x Strength x (1 + Expertise).
- `DragonsEmbraceHealerLogTests` checks each `applybuff` of 1002854 by Sylvie or Vigour on itself: an application of the
  exact replay within 0.1 s, and the engine's amount within 1% of the log's.
- Each of these tests does nothing without the fights in data/fights.

## Code

- `tests/FellowshipSim.Tests/AbsorbCritReadingTests.cs`: `AbsorbCritReadingTests`,
  `AbsorbCritReadingTests.The_Exact_Replay_Has_The_Logs_Absorb_Crits`
- `tests/FellowshipSim.Tests/AbsorbRowPairingTests.cs`: `AbsorbRowPairingTests`
- `tests/FellowshipSim.Tests/BrilliantFlareLogTests.cs`: `BrilliantFlareLogTests`, `BrilliantFlareLogTests.Expertise`
- `tests/FellowshipSim.Tests/DragonsEmbraceHealerLogTests.cs`: `DragonsEmbraceHealerLogTests`
