# 0175. A pattern reading's lines keep the logs' base damage a second and weigh each fight the same

Status: Accepted

## Context

A pattern reading has the party's hits taken of one logged fight or of several, grouped by name, target, count and phase
(boss or trash). Each group with a landed hit becomes one `incoming_hit` line.

- The sim rolls no crit of an enemy (`DamageTakenFormula.EnemyCritChance`). A line's amount therefore includes the logs'
  crits.
- A spread roll of s is uniform over 1 ± s / 2 (`IncomingRolls.Spread`). Its standard deviation is s / (2 sqrt 3).
- A spread roll of 1 ± 1 is never below 0.
- A line's rate differs from fight to fight. The interval has the rate of every fight together.
- One refreshed damage over time on a member has at most one tick a period.
- Over the 41 whole-fight files of patch 0.5.1.0 the default list with these spreads has the logs' 5 s spikes within 0.78
  to 1.16 by role and phase. That is nearer 1 than a pool of every hit and gap, and nearer 1 than the median of the
  fights' own spreads (`DefaultListFitTests`, pattern-spikes/default-list-fit.txt).

## Decision

- `amount` is the mean of the base amounts of the landed hits of the line's group and of the groups folded into it,
  crits included.
- `spread` is `SpreadOfCv` times the coefficient of variation of those amounts, each fight of equal weight
  (`WeightedCoefficientOfVariation`), at most `MaxSpread`. The spread roll has mean 1, so the amount stays the mean hit.
- `SpreadOfCv` is 2 sqrt 3. It converts a coefficient of variation to a spread.
- `MaxSpread` is 2.
- `interval_sigma` is sqrt(ln(1 + c²)) for the coefficient of variation c of the gaps between casts in each fight's
  phase time in combat. Each gap is over its fight's mean gap, and each fight has equal weight. The value is at most
  `IncomingHitLine.MaxIntervalSigma`, and a line with fewer than `MinGaps` gaps has none. The roll has mean 1, so the
  interval stays the mean gap.
- In the spreads each fight's landed hits and gaps each weigh 1 / their count, so each fight weighs the same. A reading
  of one fight weighs each hit and gap the same.
- `interval` is the amount times `MembersACast` times the hits a member takes of an event (`burst` times a damage over
  time's ticks), over the group's base amount a second in its phase's seconds. The line therefore has the logs' base
  damage a second.
- A damage over time whose interval is under its duration has the duration as its interval, and the amount that keeps
  the logs' rate.
- `burst` and `burst_gap` are the median burst and the median gap within bursts, for a median burst of 2 casts or more.
- `school` is the plurality of the hits' schools. `preset` is the plurality of the presets of the hits of that school.
- `FoldShare` is 0.01. A group under 1% of its phase's base amount folds into another group and has no line of its own.
  A list therefore has a line for each kind of hit that matters to a healer.
- `Folded` and `Hosts` fold such a group into the phase's group of the same target and name with the most base amount,
  else the group of the same target with the most, else the group of the same name with the most. With none, the group
  keeps its line. The logs' rate of each phase is kept whole, and a target's rate with it whenever the target has a line.

## Code

- `src/FellowshipSim.Engine/Replay/PatternReading.cs`: `PatternReading.Kinds`, `PatternReading.SpreadOfCv`,
  `PatternReading.MaxSpread`, `PatternReading.MinGaps`, `PatternReading.WeightedCoefficientOfVariation`,
  `PatternReading.FoldShare`, `PatternReading.Folded`, `PatternReading.Hosts`
