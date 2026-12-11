# 0109. Relic utility abilities model their timing and their game data values

Status: Accepted

## Context

Bloodrite Fervor is ability 185, a relic ability. It applies its buff to every player within 4000 units, the caster
included. It is instant, with no global cooldown and no charges, on a cooldown of its own (tag
`Cooldown.RelicPower.PartyMoveSpeedBuff`, shared with no other relic). Game data (build 26320967):
`ExecuteUbergraph_GA_RelicPower_PartyMoveSpeedBuff` offset 308 applies `GE_RelicPower_PartyMoveSpeedBuff_Buff` alone, and
the row `RelicPower.PartyMoveSpeedBuff.CooldownRecoveryIncrease` has no reader. Its cooldown is 90.0 s (`CT_RelicPowers`
row `RelicPower.PartyMoveSpeedBuff.Cooldown`) and its buff lasts 12.0 s (row `RelicPower.PartyMoveSpeedBuff.Duration`).
The buff is effect 156 with one modifier, MoveSpeed Multiplicitive x1.5 (row
`RelicPower.PartyMoveSpeedBuff.MoveSpeedScaler`). Effect 156 has no stacking type, so each application is an instance of
its own. Combat logs: Mara casts it 0.77 s after Skittering Blades (3M2vWr8taxVfTQFY fight 53 @ 89.555), Stalker Step
follows 0.30 s after it (fjrCax7VzGmMZw6h fight 26 @ 67.411), and the shortest gap between two casts is 90.1 s
(b649dhNptyW132Tm fight 5 @ 517.886).

Conjure Portal is ability 1504, a relic ability. It is instant, with a 1.5 s global cooldown of its own that Haste
shortens, and a 120 s cooldown (row `RelicPower.Portal.Cooldown`) times the relic cooldown gem factor. The cast applies no
effect to the caster. Portal Sickness (effect 2176, 20 s, with no stat modifier) comes from the use of the portal. Its
padding cooldown, row `Hero.AbilityPaddingCooldown.Default.Duration` (0.3 s), ends inside its global cooldown. Game data
(build 26320967).

Relic Teleport is ability 1506, a shared ability: the use of a Conjure Portal portal. It has no cast time, no cooldown and
no damage, and combat logs have a cast event for it alone. Game data (build 26320967): `GA_RelicPower_Portal_Interact`
sets no `GlobalCooldownGameplayEffectClass`, no `CooldownTags` and no `BlockedByPaddingCooldown`. The global cooldown
check of `UCRGameplayAbility::CanActivateAbility` (exe 0x1450DC780) passes an ability with no such class (null tags at
0x1450DC801). Combat logs: Mara uses it 0.636 s and 0.804 s after Conjure Portal, inside its 1.5 s global cooldown
(Zta3LQdvVbPJ9Whz fight 6 @ 187.280, GXFz3pZ94aQr2chV fight 3 @ 463.138), and inside her own 1 s global cooldown
(v8rhNxVc3PwDqzBA fight 4 @ 678.493, w7khnMKAa4TxXrmC fight 23 @ 704.934).

Portal Sickness is effect 2176: "Prevents you from using portals". Relic Teleport applies it for 20 s (the game data record's
`appliedBy` and `duration`). Combat logs: 293 uses of Relic Teleport, the shortest gap between two of one player 20.402 s.

Chickenize! is ability 1478, a relic ability: "Instantly turn your target into a chicken. Chickenize! can only be used a
limited amount of times per dungeon. The charges are shared by everyone in the party. ... Can be used during Global
Cooldown." The game data has its cooldown and the party's uses per dungeon.

Major Dispel is ability 187, a relic ability: "Instantly Dispel all harmful magic effects from you and your allies in a
large radius around you. Can be used during Global Cooldown." The game data has its cooldown.

Each mount has its own ability: the game data abilities with a mount as owner. The mount cast duration is 1.5 s in the
game data.

## Decision

- `BloodriteFervor.CooldownSeconds` (90.0), `BloodriteFervor.BuffSeconds` (12.0) and `BloodriteFervor.Buff` (effect 156)
  hold the `CT_RelicPowers` values. `BloodriteFervor.Buff` has no modifier: the engine has no MoveSpeed stat.
  `BloodriteFervor.Execute` applies `Buff` to the caster alone. The ability sets `IgnoresGcd`.
- `ConjurePortal` has `GlobalCooldownSeconds` 1.5 with `GlobalCooldownScalesWithHaste`, and `CooldownSeconds` 120.
  `ConjurePortal.Execute` starts the cooldown alone.
- `RelicTeleport` sets `IgnoresGcd`. Its `Execute` applies `PortalSickness` to the caster, and `CanCast` is false under it.
  Without it, an action list with Relic Teleport casts it without end at one time of the fight.
- `Chickenize` and `MajorDispel` set `IgnoresGcd`, and their `Execute` starts the cooldown alone.
- `MountSummon.CastTimeSeconds` (1.5) is the mount cast duration. `MountSummon.MountAbilityIds` lists the game data's
  mount abilities, and `MountSummon.IsAbility` matches each of them.

## Code

- `src/FellowshipSim.Core/Customization/CommonAbilities/BloodriteFervor.cs`: `BloodriteFervor.CooldownSeconds`,
  `BloodriteFervor.BuffSeconds`, `BloodriteFervor.Buff`, `BloodriteFervor.Execute`
- `src/FellowshipSim.Core/Customization/CommonAbilities/ConjurePortal.cs`: `ConjurePortal.ConjurePortal`
- `src/FellowshipSim.Core/Customization/CommonAbilities/RelicTeleport.cs`: `RelicTeleport.RelicTeleport`,
  `RelicTeleport.PortalSickness`, `RelicTeleport.CanCast`, `RelicTeleport.Execute`
- `src/FellowshipSim.Core/Customization/CommonAbilities/Chickenize.cs`: `Chickenize.Chickenize`
- `src/FellowshipSim.Core/Customization/CommonAbilities/MajorDispel.cs`: `MajorDispel.MajorDispel`
- `src/FellowshipSim.Core/Customization/CommonAbilities/MountSummon.cs`: `MountSummon.CastTimeSeconds`,
  `MountSummon.MountAbilityIds`, `MountSummon.IsAbility`
