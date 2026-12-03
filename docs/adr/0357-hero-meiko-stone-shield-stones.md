# 0357. StoneShield models each stone's health, the soak and the Stones aura in the engine

Status: Accepted

## Context

Stone Shield is ability 1122: "Summon 3 protective stones around you that spin in a wide circle, dealing 135.2% of
Agility physical damage 4 times to all nearby enemies. ... Stone Shield gains Cooldown Acceleration equal to your Haste.
Can be used during Global Cooldown". It has a 30 second cooldown and 2 charges. The stones' damage is ability 1121,
logged as effect 1572.

The game's stone rules are in `GA_Meiko_Passive_DamageSoakBuff_Monitor` (ability 1121). A cast puts
`Constants.MaxNumStones` full stones up in place of the stones before. While a stone stands, Meiko has the soak (her
damage × 0.65) and a stack of Stones a stone (+20% Armor each). After each enemy hit, the stones lose 0.35 / 0.65 of the
health the hit took from Meiko with its absorbed part (monitor 5666 to 6054), the newest stone first. A stone at 0
breaks, and the loss past the last stone is gone. The stones lose nothing for `Constants.DamageDuration` s after the
cast, and nothing from a stagger or environment hit.

- A stone's health scaler is 1 + 2 × (CritChance + Haste + Expertise + Spirit). The 2 is a literal of the monitor's
  graph (`Get Secondary Attribute Based Scaler`, offset 810). The monitor never reads the row
  `TotalSecondaryStatModifier`.
- The soak is effect 1571: IncomingDamageMultiplier × `Constants.IncomnigDamageMultiplier` (0.65, MultiplyCompound),
  infinite, on Meiko while a stone stands. Its row is `Meiko.DamageSoakBuff.IncomnigDamageMultiplier`; the monitor
  applies it at offset 6144 and removes it at 4057. No combat log has an event of 1001571.
- Stones is effect 1574: Armor Multiplicitive 1 + `Constants.ArmorIncrease` a stack, a stack a stone, at most
  `Constants.MaxNumStones` (`BPL_Hero_Meiko_Utils:MeikoUtils_AddStone` 679 to 791). Combat logs (7Zmfx9gq6HjvThzc
  fight 2) have 37 applications of 1001574 at 3 stacks and 65 stacks lost one by one. The magnitude 1 + 0.2 × stones adds
  to the other Multiplicitive Armor modifiers (The Oak's). In exact replay Meiko's hits with the Armor flag read the
  log's at a median of 1.000 to 1.001 at each Armor state of 0 to 3 stones with The Oak (2NwV9b6jdhFnzXJk fight 2,
  BWFTRPJkz24QLjxM fight 2) and at 3 stones without it (DYL3Ph6Fkgp8jVbw fight 1). 3M2vWr8taxVfTQFY fight 53's states of
  1 stone read 1.012 to 1.013 (`data/research/tank-healer/tank-armor-terms/Meiko-terms.tsv`).
- A replay sets each aura to the log's stacks at its steps.
- Earthwell (talent 96): "Serenity now prevents your Stone Shield from losing health for 0.1 seconds per stack of
  Serenity consumed." A Serenity of one stack or more puts effect 2449 on Meiko for stacks ×
  `Serenity.Constants.InstantSelfDefensiveChargeDamageSoakBuffInvinsibilityDurationPerStack` s, and the stones lose
  nothing while it is up (Serenity's graph 1620 to 1924, the Stone Shield monitor 5025 to 5095). Combat logs
  (7Zmfx9gq6HjvThzc fight 2) have 42 applications of 1002449 from ability 1119. Earthwell's stacks also count for
  Everlasting Spirit's pulse.
- Harmonic Residual (talent 106): "While your Twin Souls: Bulwark is on cooldown your Stone Shield is reinforced, causing
  it to diminish by 85% of the normal value when soaking damage." The Stone Shield monitor 5162 to 5357 under effect
  3138's tag multiplies the loss by row `Meiko.TauntTotem.Talent.DamageReductionWhileOnCooldown.StoneShieldReductionScaler`
  (0.85).

## Decision

- `StoneShield` keeps each stone's health in an array, newest last. `Execute` fills `Constants.MaxNumStones` stones at
  `StoneHealthAt` and sets the time the stones start to lose health.
- `StoneShield.SecondaryStatScale` is 2.0, the monitor's literal.
- `StoneShield.Soak` is an internal aura (log ID 0) with IncomingDamageMultiplier × 0.65, up while a stone stands. The
  replay's sync to the log's auras removes an aura with a log ID at each step, and no log has 1001571.
- `StoneShield.Stones` is effect 1574 with a stack a stone and Armor `Increased` by 1 + `Constants.ArmorIncrease`.
- `StoneShield.Soaked` runs after each hit on Meiko: the stones lose (amount + absorbed) / 0.65 × 0.35, times each of
  `LossMultipliers`, newest stone first. Each broken stone takes a stack off Stones, and the last one removes Stones
  and Soak.
- `StoneShield.LossMultipliers` are read at each hit. `HarmonicResidual.Bind` adds the 0.85 scaler while Twin Souls:
  Bulwark is on cooldown.
- `StoneShield.NoLossUntil` is the end of a time with no stone loss. `Earthwell.Bind` sets it at each Serenity of one
  stack or more to stacks × the per-stack duration.
- `StoneShield.FollowStonesAura` runs before each incoming hit and makes the stone count equal Stones' stacks, so a
  replay's stones come and go with the engine's hits, as a sim's. A stone the aura adds is full, and Soak is up while a
  stone stands.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/StoneShield.cs`: `StoneShield.Execute`, `StoneShield.SecondaryStatScale`,
  `StoneShield.StoneHealthAt`, `StoneShield.Soak`, `StoneShield.Stones`, `StoneShield.Soaked`,
  `StoneShield.LossMultipliers`, `StoneShield.NoLossUntil`, `StoneShield.FollowStonesAura`
- `src/FellowshipSim.Core/Heroes/Meiko/Talents/Earthwell.cs`: `Earthwell.Bind`
- `src/FellowshipSim.Core/Heroes/Meiko/Talents/HarmonicResidual.cs`: `HarmonicResidual.Bind`
