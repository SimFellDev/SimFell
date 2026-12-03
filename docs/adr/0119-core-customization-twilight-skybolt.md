# 0119. Twilight Skybolt: Eclipse cycle, struck enemy and healed member

Status: Accepted

## Context

- Twilight Skybolt is weapon ability 156 (weapon power 350): instant, 2 charges of 20 s. Its charges recharge with Haste
  added to their rate (game data `cooldownTimeRateScalesOff`: Haste alone).
- Eclipse is game data effect 70 "Twilight Skybolt: Eclipse" of ability 156. It gives +30% damage or healing per stack up
  to 2 stacks. Tooltip: "Eclipse stacks reset every 3 casts".
- Every logged cast of Twilight Skybolt names target -1. In the 26 Sylvie slices of patch 0.5.1.0, 81 of 1,505 hits
  struck another enemy than the player's target, each logged in the millisecond of the cast (3nm4cBv9ACQw7THd fight 7 @
  29.515, Cv2g1xmVtpGnjzL3 fight 13 @ 499.113, CwmX2Tb8GA6hyc1v fight 8 @ 91.500).

## Decision

- `TwilightSkybolt` sets `ChargesRechargeWithHaste`.
- `TwilightSkybolt.EclipseEffectId` is 70. `TwilightSkybolt.CastsPerEclipseCycle` is 3: the third cast spends the
  Eclipse stacks.
- An action list casts it on an enemy, and with `target_ally=1` on a party member.
- `TwilightSkybolt.EnemyStruck` is the cast's target in a sim, and in a replay the enemy of the log's hit. The cast
  records it in `Ability.StruckEnemy`.
- A cast on a member (`Hero.CastMember`) or with no enemy heals a member: in a replay the member the log's heal names, in
  a sim the cast's member or the member with the least health share (`TwilightSkybolt.HealedMember`). The cast records
  it in `Ability.HealedAlly`.

## Code

- `src/FellowshipSim.Core/Customization/WeaponAbilities/TwilightSkybolt.cs`: `TwilightSkybolt.EclipseEffectId`,
  `TwilightSkybolt.CastsPerEclipseCycle`, `TwilightSkybolt.Execute`, `TwilightSkybolt.EnemyStruck`,
  `TwilightSkybolt.HealedMember`
