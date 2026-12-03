# 0008. The damage pattern's default list is the pattern reader's measure of patch 0.5.1.0's whole-fight files

Status: Accepted

## Context

`tools/measure-damage-pattern.cs` runs `PatternReader` over the 41 whole-fight files in data/fights of patch 0.5.1.0
(`GamePatch.Current.Covers`). The files are of 11 dungeons: Cithrel's Fall 7, Wraithtide Vault 5, Godfall Quarry 5, Ruins
of Regath 4, Scryer's Peak 4, Urrak Markets 4, Empyrean Sands 3, Stormwatch 3, Crown of the Wild 2, Silken Hollow 2, and
Xul, The Blood Monolith 2. They have 14,570 boss seconds and 25,435 trash seconds. The tool's output, with each line's
fights, is data/research/tank-healer/pattern-spikes/defaults.txt.

The measure:

- A group under 1% of its phase's base amount first folds into a line of its target (`PatternReading.Hosts`). Each
  line's hit and cast counts include the folded groups.
- A line's amount is the mean of its landed hits.
- A line's spread is 2 sqrt 3 times the coefficient of variation of those hits, at most 2.
- A line's interval sigma is sqrt(ln(1 + c²)) of the coefficient of variation c of the gaps between its casts in each
  fight's phase time, each gap over its fight's mean gap.
- In both coefficients each fight has the same weight (`PatternReading.Kinds`).

The fit: with these spreads the list's 5 s spikes are 0.87 to 0.91 of the logs' by member role over the files' windows
in combat, and 0.78 to 1.16 by role and phase (`DefaultListFitTests`, data/research/tank-healer/pattern-spikes/default-list-fit.txt).
The list's base amount a second is 515.03, and the logs' is 515.39 over the same seconds.

Each line's sample:

| Line | Hits | Casts | Fights | Folded in |
| --- | --- | --- | --- | --- |
| `BossAutoAttack` | 9,869 | 9,550 | 38 | the auto attacks on the tank, with 346 ticks on the tank |
| `BossTankBuster` | 112 | 112 | 22 | hits on the tank alone with a base amount of 1000 or more |
| `BossPhysicalHitOnTank` | 1,652 | 1,534 | 36 | |
| `BossPhysicalHit` | 443 | 430 | 34 | |
| `BossSpellOnTank` | 889 | 833 | 34 | |
| `BossSpell` | 794 | 757 | 35 | 81 auto attacks on the others |
| `BossAoe` | 11,245 | 2,604 | 39 | 1,126 ticks on every member |
| `BossDot` | 1,144 ticks | 234 | 30 | |
| `TrashAutoAttack` | 67,308 | 66,524 | 41 | the auto attacks on the tank, with 1,102 ticks and 11 tank busters on the tank |
| `TrashPhysicalHitOnTank` | 7,802 | 7,378 | 41 | |
| `TrashPhysicalHit` | 6,870 | 5,763 | 41 | the others' auto attacks (966), spells (2,440) and ticks (1,174) |
| `TrashSpellOnTank` | 1,650 | 1,329 | 36 | |
| `TrashAoe` | 2,937 | 786 | 36 | |
| `TrashDot` | 4,506 ticks | 382 | 28 | |

## Decision

`DamagePatternDefaults` has one `IncomingHitKind` for each line of the measure, with its amount, interval, spread and
interval sigma, and `DamagePatternDefaults.Hits` lists them. `DamagePattern.DefaultHits` is that list, the pattern of a
profile with `incoming_damage=true` and no `incoming_hit` line.

## Code

- `src/FellowshipSim.Core/Engine/DamagePatternDefaults.cs`: `DamagePatternDefaults.BossAutoAttack`, `BossTankBuster`,
  `BossPhysicalHitOnTank`, `BossPhysicalHit`, `BossSpellOnTank`, `BossSpell`, `BossAoe`, `BossDot`, `TrashAutoAttack`,
  `TrashPhysicalHitOnTank`, `TrashPhysicalHit`, `TrashSpellOnTank`, `TrashAoe`, `TrashDot`, `Hits`
- `src/FellowshipSim.Core/Engine/DamagePattern.cs`: `DamagePattern.DefaultHits`
