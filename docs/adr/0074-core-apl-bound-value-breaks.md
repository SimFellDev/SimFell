# 0074. Each bound value states its break time or changes only in events

Status: Accepted

## Context

`BoundExpression.NextChange` combines the breaks of the values an expression reads. Each bound value type is either a
`BoundEventValue`, with `Until` at `SimTime.Infinite`, or states the time its value breaks with no event and the curve
it follows until then.

## Decision

- `PropertyExpression.Countdowns` are named values that count seconds down to a time (`PropertyExpression.SecondsUntil`)
  and fall by one second per second between events.
- `BoundCountdown` is the seconds until a time of `PropertyExpression.Countdowns`, falling a second per second. It breaks
  at that time, where an event starts the next pull or ends the fight. It is `PropertyExpression.NeverIn` when the time
  never comes.
- `BoundCastRemains` is the seconds until the current target's cast ends, falling a second per second to 0 at its end,
  where an event ends the cast. It is 0 while the target is not casting.
- `BoundChannelTicks` is the ticks of the ability's running channel (`channel.<ability>.ticks`), 0 while the channel
  does not run. A tick is an event, so `BoundChannelTicks` is a `BoundEventValue`.
- `BoundChannelTime` is the seconds since the ability's running channel started (`after_sec`), or the part of its
  duration gone in percent (`after_pct`). It rises with time to the channel's end, where an event ends the channel, and
  is 0 while the channel does not run.
- `BoundPrevious` is the last cast started (`prev.<ability>`): 1 when it is the ability. It changes only in a cast, so
  it is a `BoundEventValue`.
- `BoundPreviousGcd` is the last cast started on the global cooldown (`prev_gcd.<ability>`): 1 when it is the ability.
  It changes only in a cast, so it is a `BoundEventValue`.
- `BoundActiveDot` is the number of enemies in combat with a debuff (`active_dot.<name>`): an aura on them, or an effect
  the hero keeps on them (`ITargetEffects`). It falls when one runs out and rises only in an event.
- `BoundEnemyAggregate` is a debuff's remaining time over every application on every enemy in combat
  (`min:dot.<name>.remains`, `AplEnemyAggregate`). It falls by a second per second until the application it reads runs
  out. Another application appears only in an event.
- `BoundCooldown.Until` is `CooldownState.NextChargeAt`, the return of a charge. A cooldown's first use, and the start of
  a cooldown's recharge, are events.
- A cooldown's remaining time falls a second per second while the charge it waits for recharges. The fractional charges
  rise by the part of a cooldown that passes (`CooldownState.RechargePerSecond`).
- `BoundIncomingDamage` is a value of `PropertyExpression.IncomingDamageValues` over the last window
  (`incoming_damage_<n>s`, `member.incoming_hits_<n>s.pct`, `tank.incoming_damage_<n>s`). A hit adds to it in an event.
  A hit leaves it a window after it landed with no event, so the value breaks there
  (`PropertyExpression.IncomingDamageValue.Leaves`).
- The hero's absorbs (`PropertyExpression.AbsorbValue`) end at their end time with no event, so a value bound to them
  breaks at that time (`BoundAbsorb`).

## Code

- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundEventValue`, `BoundCountdown`, `BoundCastRemains`,
  `BoundChannelTicks`, `BoundChannelTime`, `BoundPrevious`, `BoundPreviousGcd`, `BoundActiveDot`, `BoundEnemyAggregate`,
  `BoundCooldown.Until`, `BoundCooldown.Falls`, `BoundCooldown.Rises`
- `src/FellowshipSim.Core/APL/Expressions/BoundIncomingDamage.cs`: `BoundIncomingDamage`
- `src/FellowshipSim.Core/APL/Expressions/BoundAbsorb.cs`: `BoundAbsorb`
- `src/FellowshipSim.Core/APL/Expressions/PropertyExpression.Names.cs`: `PropertyExpression.Countdowns`
- `src/FellowshipSim.Core/APL/Expressions/Expressions.cs`: `PropertyExpression.AbsorbValue`,
  `PropertyExpression.IncomingDamageValue.Leaves`
