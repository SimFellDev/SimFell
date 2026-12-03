# 0118. Topaz's Adrenaline Rush, Rogue's Resurgence and Essence of the Virtuoso follow the game's triggers

Status: Accepted

## Context

Rogue's Resurgence is gem ability 344 and 345: "This effect can only occur once every 20 seconds" (node value Cooldown).
UNVERIFIED: the 20 s runs from the heal.

Adrenaline Rush comes from `GA_GemBonus_HastePercentageBonusWhenTargettingUnhealthyTargetMedium` (ability 1325, ubergraph
364). It waits with `OnlyMatchExact` on `Event.Damage.Ability`, `Event.Damage.AutoAttack`, `Event.Damage.CriticalHit` and
`Event.Healing`, and needs the target's `CharacterContext.LowHealth` (152-226) with no faction test. The sender
(`CRCharacterBase` +0xB20, 0x1452E4900) tags a crit, a damage over time tick and a heal over time tick with child tags. An
exact wait skips child tags. The tag is Health <= MaxHealth x 0.3 (`LowHealthFractionTheshold`, `DefaultGame.ini`
`[/Script/fellowship.CRCharacterBase]`; the node's `HealthThreshold`). `CRCharacterBase::Tick` (0x1452F3F10, setae
0x1452F44BF) sets it once a frame, and the event reads it before the target's next Tick. It is the target's health before
the hit or heal (game-data-binary). Combat logs, the 26 Sylvie slices of patch 0.5.1.0: of her heals on a member at or
below 0.3 health before the heal, 355 of 587 non-crit direct ones come with a gain of 1001940, 15 of 127 crits and 2 of
443 ticks. Of her damage over time ticks on such an enemy, 22 of 14,834 come with a gain.

Essence of the Virtuoso is effect 1937. The node's augmentation holds it, Infinite, with `OngoingTagRequirements`
`IgnoreTags` `CharacterStatus.SpiritBuffed`. The game grants a node's augmentation at every rise past its
`RequiredGemPower` and removes it at every fall below, with no first-activation state. Every Anomalous Residue: Topaz window
of T2qLPpmMkrAtJ9B1 fight 18 (383.829, 530.946, 1400.233) and Fc8v6yWxD14GQMnV fight 19 (809.379, 958.352, 1120.143) has
effect 1937 in the Residue's frame.

## Decision

- `Topaz.RoguesResurgenceCooldown` is the 20 s lockout on the hero from the heal.
- `Topaz.BindAdrenalineRush` applies the active rank's aura on a non-crit direct hit or a non-crit direct heal on a target
  at or below the threshold, enemy or member alike.
- `Topaz.HealthBefore` gives the enemy's health share before the hit. An enemy whose health follows the fight's time
  (`DiesAt` finite) has the same share before the hit, so `HealthBefore` returns `HealthFraction` for it.
- `Topaz.NodesChanged` gives Essence of the Virtuoso at each activation of slot 5 while Spirit of Heroism is off.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Topaz.cs`: `Topaz.RoguesResurgenceCooldown`, `Topaz.BindAdrenalineRush`,
  `Topaz.HealthBefore`, `Topaz.NodesChanged`
