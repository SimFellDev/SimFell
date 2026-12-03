# 0279. Damage pattern tests derive their expected counts from a renewal process and the log-normal roll

Status: Accepted

## Context

- A damage pattern kind's events are a renewal process with the first event one interval in. A fight of L seconds with
  interval I has L / I - 1/2 events on average.
- With a log-normal interval sigma the fight has L / I + (CV^2 - 1) / 2 events, with CV^2 = e^(sigma^2) - 1.
- A log-normal roll of mean 1 (`IncomingRolls.LogNormal`) with sigma 1 has median exp(-sigma^2 / 2) = 0.6065, 99th
  percentile exp(2.3263 sigma - sigma^2 / 2) = 6.211 and CV sqrt(e^(sigma^2) - 1) = 1.3108.
- Half the gaps between events are under the log-normal median, 0.6065 of the interval. The fight's end cuts its last
  gap short, so the share is a little above half.
- A tank record's passive (`TankReducedIncomingDamage.Aura`) changes the hero record's damage-taken formula.
- In the dungeon of `DamagePatternTests` the Imps die at 30 s, before the event of that time.
- A healer alone dies to the first hit at 1 s, a wipe. The party revives `PartyRevival.Seconds` (8) later.
- `DefaultListFitTests` compares the default list's spike, the unmitigated amount over max health at level 1, with each
  whole-fight file of the patch, by member role and phase.

## Decision

- `DamagePatternTests.PatternHero` removes `TankReducedIncomingDamage.Aura` at `FightBegun`, so the pattern's hits take
  the hero record's damage-taken formula alone.
- `DamagePatternTests` expects L / I - 1/2 events a fight within 0.5%, and L / I + (CV^2 - 1) / 2 events a fight within
  1% with a log-normal interval sigma.
- `DamagePatternTests` asserts the log-normal roll's median within 2%, its 99th percentile within 3% and its CV within 5%
  of the values above, and the share of gaps under the median within 0.49 to 0.53.
- In the dungeon pattern of `DamagePatternTests` trash events run from 1 to 29 s. The event at 30 s waits with no time
  left, and downtime pauses every line. In the boss pull from 40 s the boss line's first event is one interval in, and
  the waiting event of the line of any phase comes at once.
- In the wipe case of `DamagePatternTests` the next event of the line comes the interval's 1 s of active time after the
  revival. The kills are at 1, 10, 19 and 28 s.
- `DefaultListFitTests` runs a pattern generator alone, with no hero and no member term. It runs the default list's boss
  lines in each file's boss windows and its trash lines in its trash windows, at the file's difficulty. The spike is a
  percentile of a member's sum over windows inside the phase, a window starting each second. A role's value is the
  median over the files' members of sim over log.
- The candidates of `DefaultListFitTests` differ in each line's spread and interval sigma alone: `pooled` is the
  reader's combined statistic (`PatternReading.Kinds`), `median` is the median over the fights of each fight's own line,
  and `equal` is a pool with each fight's hits and gaps at equal weight.
- `PATTERN_DEFAULT_FIT=1` runs `DefaultListFitTests`, with `PATTERN_DEFAULT_FIT_RUNS` runs a file (default 40).
  `PATTERN_DEFAULT_FIT_TRAINING=1` also runs each candidate's healer training fights, 500 fights of 300 s.
- Over the 41 whole-fight files of patch 0.5.1.0 (`pattern-spikes/default-list-fit.txt`), each role's median sim over log
  of the p95 of 5 s over every window in combat is within 0.80 to 1.20 for the default list. The test prints the phases
  apart.

## Code

- `tests/FellowshipSim.Tests/DamagePatternTests.cs`: `DamagePatternTests`, `DamagePatternTests.PatternHero`
- `tests/FellowshipSim.Tests/DefaultListFitTests.cs`: `DefaultListFitTests`
