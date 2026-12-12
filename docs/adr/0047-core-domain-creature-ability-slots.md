# 0047. Creature ability slots from the game data

Status: Accepted

## Context

A creature record's `abilities[]` has entries naming an ability and entries naming an effect. An ability entry has the
`AIBC_*` asset's own values (phase, priority, activation, timers) and the ability record's values (cast, range, target
policy). Game data writes `difficultyUnlocked` only above 0. A cast of Searing Fissure (ability 2176) logs its hits as 2312.
A selection field unset in the asset has the native constructor default of its policy class (Fellowship_Data_Extractor
WP01).

## Decision

- `CreatureAbilitySlot` is an `abilities[]` entry naming an ability, with its hits and applied effects.
- `CreatureAbilitySlot.PhaseTag` is the phase's tag, `AIPhase.DefaultCombat` for the phase named Default Combat, and null
  where the creature's `phases` has no tag for the slot's phase.
- Among an enemy's ready slots, the slot of the highest `Priority` casts.
- `CreatureAbilitySlot.DifficultyUnlocked` is the game's difficulty number from which the slot is in use; 0 means every
  difficulty.
- `CreatureAbilitySlot.RequiredPinnacleTier` is the Pinnacle tier of the slot (game data `requiredPinnacleTier`, `Hard` or
  `Nightmare` in build 27271866); null means every tier.
- `CreatureAbilitySlot.Interruptible` is the slot's asset property `IsAbilityInterruptable`. `CastInterruptible` and
  `ChannelInterruptible` are the ability's own flags.
- `CreatureAbilitySlot.Padding` is the slot's `PostAbilityPadding`: no slot of the enemy casts for that time after this
  slot's cast.
- `CreatureAbilitySlot.AutoAttack` is game data tag `AbilityType.AutoAttack`, and `Area` is `AbilityType.Aoe`.
- `CreatureAbilitySlot.SubAbilities` lists the abilities the ability's record names in `additionalAbilities` and `grants`,
  and the abilities whose record has it as `triggeredBy` or `subcastOf`. A cast of the slot logs their IDs.
- `CreatureActivation` is the asset property `ActivationType` of an `AIBC_*` phase ability (game data `activation`), and
  decides how a slot starts a cast.
- `CreatureTargetRule` is the ability's `TargetAcquisitionPolicy` and `TargetSelectionPolicy` (game data
  `targetAcquisition` and `targetSelection`). An ability with no policy in the asset has a null `CreatureAbilitySlot.Target`.
  Each property initializer of `CreatureTargetRule` is its policy class's native constructor default. `PreferredTags` and
  `AvoidedTags` are `CreatureTag` members (ADR 0262).

## Code

- `src/FellowshipSim.Core/Domain/CreatureAbilitySlot.cs`: `CreatureAbilitySlot`, `PhaseTag`, `Priority`,
  `DifficultyUnlocked`, `RequiredPinnacleTier`, `Interruptible`, `Padding`, `AutoAttack`, `Area`, `SubAbilities`, `Target`
- `src/FellowshipSim.Core/Domain/CreatureActivation.cs`: `CreatureActivation`
- `src/FellowshipSim.Core/Domain/CreatureTargetRule.cs`: `CreatureTargetRule`, `CreatureTargetRule.PreferredTags`,
  `CreatureTargetRule.AvoidedTags`
