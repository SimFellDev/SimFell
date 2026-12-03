# 0096. Hunter's Focus counts the struck enemy and skips a cast that healed an ally

Status: Accepted

## Context

- Hunter's Focus is sigil 42. Tooltip: "Your targeted offensive abilities grant you Haste rating for a time, stacking up
  to a maximum. The Haste is lost if you use a targeted offensive ability on any other enemy." Effect 2141 "Trait :
  Focused Haste".
- Effect 2141's duration is `Trait.OffensiveAbilityHasteRatingStacking.Duration`, 8 s, restarted by each stack. Its
  maxStacks is `Trait.OffensiveAbilityHasteRatingStacking.MaxStacks`, 5.
- In the 26 Sylvie slices of patch 0.5.1.0, a Twilight Skybolt cast (target -1) with its hit on another enemy than the
  focus logs removebuff and applybuff of 1002141 in the cast's millisecond (kYCNMwGW6cRKngr2 fight 2 @ 108.657). 402 of 495
  pre-cast checks with the engine's stacks off the log's came within 8 s of a Skybolt cast.
- Game data (build 26320967): `GA_Trait_Passive_OffensiveAbilityHasteRatingStacking` (ability 1481) returns at the commit
  when the cast's target is friendly or neutral (ubergraph 1227 to 1554). Every Skybolt cast passes its query
  (abilityTags `Skill.Offensive` and `Targeted`).
- In the same slices, all 1,505 Twilight Skybolt casts with a hit on an enemy log an event of 1002141 within 50 ms. None
  of the 659 casts with a heal on a member does, except 35 within 5 ms of a Nettlebolt, Prickly Vine or Shroomsplosion
  cast (gZdryvDb9th8XxqM fight 5 @ 18.102 and 18.769; @ 552.945, with the buff's removal 8 s after its refresh at
  546.030).

## Decision

- `HuntersFocus.DurationSeconds` is 8.0 and `HuntersFocus.MaxStacks` is 5. `HuntersFocus.Buff` is effect 2141 with them.
- `HuntersFocus.Bind` counts only abilities with `Ability.TargetedOffensive`.
- `HuntersFocus.Bind` counts a cast on `Ability.StruckEnemy` when the cast's hit picks its enemy, and on the cast's
  target otherwise. A different enemy from the focus removes the stacks before the new stack.
- `HuntersFocus.Bind` gives a cast with `Ability.HealedAlly` set no stack, no refresh and no removal.

## Code

- `src/FellowshipSim.Core/Customization/Sigils/HuntersFocus.cs`: `HuntersFocus.BuffEffectId`,
  `HuntersFocus.DurationSeconds`, `HuntersFocus.MaxStacks`, `HuntersFocus.Buff`, `HuntersFocus.Bind`
