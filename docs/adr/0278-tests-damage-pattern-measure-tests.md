# 0278. Damage pattern measure tests compare imported patterns and party terms with the whole-fight logs by level

Status: Accepted

## Context

- The sim's party members avoid no hit, so the sim's unmitigated amount has every hit. In the logs the tank's avoided
  hits are 0.13 to 0.94 of its landed unmitigated damage in the nine healer fights
  (data/research/tank-healer/party-tank-effects/avoided.txt), 1,448 hits in p8VJDcBdxa7ghqG3 fight 124 (Xavian).
- The default list (`DamagePatternDefaults.Hits`) is measured over the 41 whole-fight files of the patch (boss 14,570 s,
  trash 25,435 s).
- `PatternFidelityTests` medians over the 41 files of 0.5.1.0 with the heroes' terms
  (pattern-model/fidelity-levels-hero-terms.txt):
  - Level 1: 0.990 tank members, 0.968 DPS members, 0.975 tank heroes, 0.974 healer heroes.
  - Level 2: 1.023 tank members, 0.956 DPS members. Level 3: 0.995 tank members, 0.976 DPS members.
  - A hero's own level 2: 1.113 tank heroes, 1.206 healer heroes. It is the hero's formula and action list.
- The members' spike: with each line's spread and interval sigma from its log (`PatternReading.Kinds`), the 95th
  percentile of 5 s over max health is 0.897 (tank members) and 0.891 (DPS members) of the logs'
  (pattern-spikes/fidelity-levels-psp-after.txt). With uniform spreads of 0.2 it was 0.665 and 0.624
  (fidelity-levels-psp-before.txt). The heroes' own spikes are their formulas and action lists.
- `PatternReader` rounds a line's amount to 0.1 and its interval to 0.001.
- In the Ruins of Regath fight of `PatternReaderTests` the boss phase has no auto attack line, and the trash phase has
  one.

## Decision

- `LoggedUnmitigatedTaken` sums the log's unmitigated damage of an enemy's hits on each member, for the log side of the
  healers' sim tests. A hit with no `unmitigatedAmount` (a miss, dodge or parry) counts the mean `unmitigatedAmount` of its
  ability's landed hits on the member in the file, the rule of `Core.Domain.TankMemberShares`.
- `PatternFidelityTests` runs over every whole-fight file of the patch with a slice of a tank or a healer player: a dungeon
  sim of the fight with that player (its `combatantinfo` character and its hero's default action list), the log's party
  (`PartyReader`), the fight's dungeon (`DungeonReader`), the fight's own pattern and `deaths=false`, beside the log's
  members (`PartyLevels`). Each member's levels a second, sim over log:
  1. Unmitigated: an avoided hit at its hit's amount in the sim, and at the mean of its ability's landed hits in the log
     (`LoggedHit.Counted`).
  2. After the member's mitigation, before every absorb and heal: the sim's `DamageTaken.Amount` +
     `DamageTaken.Absorbed` over the member's `PartyMember.Sustain`; the log's `amount` + `absorbed`.
  3. The damage the simulated hero's role answers: level 2 less the heals and absorbs of every source with no cast in the
     sim. In the sim, a member's level 2 × its sustain, and a tank hero's level 2 less its external healing required; in
     the log, level 2 less the heals and absorbs of every player but the simulated one.
  4. Health lost (the log's `LoggedHit.HealthLost`), and deaths a fight: the log's `death` events and the sim's falls to 1
     health (a member at 1 health falls again once it is above 1).
- The spike is the 95th percentile of a member's level 2 in a 5 s window starting each second, over its max health.
- `PatternFidelityTests`' tolerances apply to the median over every slice member of a role. The spike ratio's range is
  0.80 to 1.20. A hero's own level 2 and spikes are printed alone.
- `PatternFidelityTests.SimMember.ByClass` has 6 entries: level 1 by damage class, then level 2 by damage class.
- `PATTERN_FIDELITY=1` runs `PatternFidelityTests`. `PATTERN_FIDELITY_FIGHTS` (default 50) sets the fights a slice, and
  `PATTERN_FIDELITY_LABEL` names the text in data/research/tank-healer/pattern-spikes/.
- `PatternSpikeDecompositionTests` splits the gap between a pattern's spikes and a log's at level 1 (the unmitigated base
  amount), over every whole-fight file of the patch with a slice of a tank or a healer (`PatternFidelityTests.Slices`).
  Each file's own lines (`PatternReader`) run in a generator of the pattern's process alone (no hero, no member term) on
  the log's boss and trash windows, in variants each changing one part:
  - `today`: the reader's lines with each interval a uniform roll of its interval spread (the pattern's 0.2 for none),
    with no interval sigma. Before the reader measured the spreads, `today` had the median amount and both spreads of 0.2.
  - `mean`: the amount at the mean of the line's landed hits, the interval rate-matched to it.
  - `amounts`: each hit's amount drawn from the line's landed hits, crits among them; `no crit` without them.
  - `gaps`: `amounts`, with each interval drawn from the line's gaps between casts in its phase's time.
  - `log times`: the log's own casts, members and times, each hit's amount drawn from its line's landed hits.
  - `log times, mean`: the log's own casts at the line's mean amount.
  - `log, no crit`: the log with each crit at its line's mean landed amount without crits.
  The spike is the 95th percentile of a member's 5 s sum (a window starting each second) over its max health, sim over
  log, as the median over the members of a role. `PATTERN_SPIKES=1` runs it, and `PATTERN_SPIKES_RUNS` (default 40) sets
  the runs a file.
- `PartyTermMeasureTests` measures the terms of a party member other than the hero in a healer's sim, over every
  whole-fight file of the patch with a healer (`PartyLevels`, the healer as the simulated player,
  `MemberDamageTakenAuras.All` as the excluded auras):
  - A tank member's mitigation share of each class: level 2 over level 1 of the hits outside the excluded auras, an
    avoided hit at its counted amount in level 1 and at 0 in level 2.
  - A DPS member's mitigation: level 2 over the damage-taken formula's amount of the landed hits outside the excluded
    auras (`MemberLevels.FormulaOutside`).
  - Each member's sustain: level 3 over level 2 of every hit, and the same heals and absorbs a second.
  Each value has its per-file values. `PARTY_TERMS=1` runs it, and the text goes to
  data/research/tank-healer/pattern-model/party-terms.txt.
- `PatternReaderTests`' named whole-fight files are of patch 5.2.0. Each expected value is computed in the test from the
  file's own damage events, with the Eternal level's damage scale as a number.
- `PatternReaderTests` allows 0.98 to 1.02 on the pattern's rate over the log's, from the rate match and the rounding of
  amount and interval.
- `PatternReaderTests` skips the amount check of a periodic line with its duration as its interval. That line's amount
  is the logs' rate in place of the mean landed hit.
- `PatternReaderTests` checks the combined reading of the patch's whole-fight files. Its check of the default list returns
  unless exactly 41 readings exist: a new file of the patch is a new measure.
- `MeikoTankSimTests` sims three imported WP16 fights with a Meiko tank: Empyrean Sands 7Zmfx9gq6HjvThzc fight 2 and
  GXFz3pZ94aQr2chV fight 3, and Cithrel's Fall Hzc78X3TFPvMVnhb fight 3. Each sim has the log's character, dungeon and
  party, Meiko's default action list, `incoming_damage=true`, and 500 fights at 4 threads, against the log's numbers a
  second of the fight. `MEIKO_SIM=1` runs the sims and writes them beside the logs' numbers. Without the files the tests do
  nothing.
- `MeikoTankSimTests.LogNumbers` (data/research/tank-healer/absorb-driver/answer.md): L is the sum of
  `HitTakenPair.LogHealthLoss` over the hits of the slice's exact replay, X the parts of other players' `absorbed` events
  on the hero's enemy hits, O the parts of its own, and H the hero's heals on itself. DTPS is L + X, net damage L + X − H,
  self-healing H with its overheal, and self-absorbed O. DPS is the damage of the hero and its pets on enemies, absorbed
  parts included.

## Code

- `tests/FellowshipSim.Tests/LoggedUnmitigatedTaken.cs`: `LoggedUnmitigatedTaken`
- `tests/FellowshipSim.Tests/PatternFidelityTests.cs`: `PatternFidelityTests`, `PatternFidelityTests.Slices`,
  `PatternFidelityTests.SpikeRatio`, `PatternFidelityTests.SimMember.ByClass`
- `tests/FellowshipSim.Tests/PatternSpikeDecompositionTests.cs`: `PatternSpikeDecompositionTests`
- `tests/FellowshipSim.Tests/PartyTermMeasureTests.cs`: `PartyTermMeasureTests`
- `tests/FellowshipSim.Tests/PatternReaderTests.cs`: `PatternReaderTests`
- `tests/FellowshipSim.Tests/MeikoTankSimTests.cs`: `MeikoTankSimTests`, `MeikoTankSimTests.LogNumbers`
