# 0046. A cooldown recharges at a rate read again only when its inputs change

Status: Accepted

## Context

Cooldown recovery depends on haste, the Cooldown Recovery attribute and cooldown accelerations. These inputs change only
in events: an aura gained, removed or run out, a new acceleration or recovery source, or a new stat block. A recharge
reads its rate on nearly every `CooldownState.Advance`, and nearly every read finds the inputs unchanged.

## Decision

- `CooldownState` holds the charges and recharge of one ability. A spent charge starts recharging at once when no charge
  recharges, and charges recharge one at a time. The timer holds cooldown-seconds and drains at a rate, 1 for real time.
  The rate changes during a recharge (cooldown recovery, and haste for a charge ability).
- `Hero.AuraChanged` runs on every aura gained or removed. An aura with a modifier of `StatType.CooldownRecovery`,
  `StatType.Haste` or `StatType.HasteRating`, or an aura in `CooldownAccelerationAuraKeys`, advances every cooldown state
  to now at the old rate, so the new rate applies from that moment. Any other aura leaves the recharges.
- `Hero.CooldownRateInputs` returns a version. The version changes when one of these changes: the auras' stat versions
  of cooldown recovery, haste and haste rating, the count of `CooldownAccelerations`, `CooldownRecoveryBonuses` and
  `CooldownRecoveryCompounds`, the count of changes to acceleration auras, and the stat block or its version. Each input
  is a field of its own and is compared on its own. It removes expired auras first, as the rate's own read of the auras
  does, so the version matches what `CooldownRate` reads.
- `CooldownState.Advance` marks the rate stale on a full cooldown and reads it again only while a charge recharges, for
  speed: a full cooldown reads no rate, and `CooldownState.Spend` reads the rate when a recharge starts.
- `CooldownState.ReadRate` reads `Hero.CooldownRate` only when that version differs from the version of its last read.
  `CooldownState` reads the rate and its inputs from the `Hero` directly, with no delegate, for speed.
- `Hero.CooldownRate` is the Cooldown Recovery attribute, or 1 for an ability with `IgnoresCooldownRecovery`, plus
  `CooldownAcceleration` on that ability, plus `GetHaste` for an ability with `ChargesRechargeWithHaste`. The terms add;
  no source multiplies them.
- `Hero.CooldownRecovery` is 1 plus the auras' cooldown recovery bonuses, plus the bonus part of each multiplier source
  (Chronoshift, Strand of Eternity, Invictus), times each compound source (Event Horizon).
- `CooldownState.Reduce` takes cooldown-seconds off the charge recharging. The reduction is a flat amount of
  cooldown-seconds, so it is fewer real seconds while cooldown recovery is fast.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.AuraChanged`, `Hero.CooldownRateInputs`, `Hero.CooldownRate`,
  `Hero.CooldownRecovery`, `CooldownState`, `CooldownState.Advance`, `CooldownState.Spend`, `CooldownState.ReadRate`, `CooldownState.Reduce`
