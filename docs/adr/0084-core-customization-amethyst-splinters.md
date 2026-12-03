# 0084. Amethyst Splinters runs as one hasted periodic effect per target with a carried-over magnitude

Status: Accepted

## Context

Amethyst Splinters is aspect 31. Its damage half is effect 101, tagged `EffectType.Dot`. Effect 101 cannot crit. Its heal
half is effect 100, tagged `EffectType.Hot`, with rank run `Buff.HealPercentage`. The heal half's tooltip reads "When you
Critically Heal an ally, they are healed for an additional 4% / 6% / 8% / 11% of that amount over 8 seconds".

Game data gives a duration of 8.0 s and a tick period of 2.0 s at every rank. The period is hasted. The effect has no tick
on application. Its ticks run on the game's period timer. The period is divided by the instigator's Haste at application.
Each Haste change re-arms the period with the fraction left carried over, as `HastedTimer.Update` does. On the server frame
after the duration runs out the effect ends with a partial tick. The partial tick's factor is the hasted progress left
(elapsed / period). The game skips a partial tick under its minimum partial tick time (`DefaultGame.ini`). The effect
ends on the enemy's death and on the hero's death with no partial tick (`EffectLogic.RemoveOnDeath`,
`EffectLogic.RemoveOnSourceDeath`).

Each tick is an equal share of the splinter's damage, `DurationSeconds / TickPeriodSeconds` ticks. Haste adds ticks within
the duration. The total is X% x (1 + haste).

Combat logs, 23 Mara fights: most removals with no death have a tick in their frame. T2qLPpmMkrAtJ9B1 fight 18 @ 53.144
has a tick after the full ticks, one duration after the crit.

Combat logs of the heal half: 1cAfr4DvZKzMqV76 fight 10 (rank 4, 2,363 ticks), Prvc4XmbdHBaVRKy fight 12 and
7Zmfx9gq6HjvThzc fight 2 (rank 1, 3,634 and 1,471 ticks). Of these, 2,144, 3,477 and 1,379 ticks are within 1.5 + 0.2% of
the rule, and every tick is within 2%. The first ticks of a fresh application are 0.995 of share x raw / 4, since the log
rounds each tick down. The removal is 8.015 s after the last crit. The research is in
`data/research/tank-healer/wp15-vigour/amethyst/`.

## Decision

- `AmethystSplinters.DurationSeconds` (8.0), `TickPeriodSeconds` (2.0) and `BaseTicks` (`DurationSeconds /
  TickPeriodSeconds`) hold the game data values of every rank.
- `AmethystSplinters.Splinter` is one application on one enemy. It lasts from the crit that finds no splinter running
  until its duration runs out. `Splinter.Begin` starts `PeriodicEffect.BeginHasted` with `tickOnStart: false` and
  `partialFinalTick: true`.
- A tick's amount is `TickValue` times the tick's fraction. `TickValue` comes from the crit's dealt amount. That amount
  already has the hero's damage buffs, so `ApplyDamage` receives the tick with a crit chance of 0 and a multiplier of 1.0.
- A crit with a splinter running adds its share to the time left's unhasted ticks: the new `TickValue` is (crit share +
  time-left ticks) / `BaseTicks`. The crit restarts the duration timer alone on the same effect (`PeriodicEffect.Refresh`),
  and the next tick reads the new magnitude. A crit after the duration runs out applies a new effect with a new period
  timer.
- `hero.OnDied` and `SimulationContext.EnemyDemising` stop the splinter with no partial tick.
- `AmethystSplinters.BindHeal` applies the same rule to heals. A tick is share x the crit's `amount + overheal` /
  `BaseTicks`, every 2 s divided by the hero's Haste, with no tick on application and a partial last tick. A crit with the
  heal running adds the unhasted ticks of the time left, restarts the duration and keeps the rhythm. Every crit heal of
  the hero's starts or refreshes it, a crit tick of a heal over time included. Its own ticks never crit.

## Code

- `src/FellowshipSim.Core/Customization/Aspects/AmethystSplinters.cs`: `AmethystSplinters.DurationSeconds`,
  `AmethystSplinters.TickPeriodSeconds`, `AmethystSplinters.BaseTicks`, `AmethystSplinters.Splinter`,
  `AmethystSplinters.Bind`, `AmethystSplinters.BindHeal`
