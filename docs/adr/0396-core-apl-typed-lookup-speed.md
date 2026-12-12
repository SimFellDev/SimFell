# 0396. Ardeos's dots by an enemy's slot, and bound expressions' aura, dot and cooldown lookups by handle: an Ardeos sim 19% faster

Status: Accepted

## Context

- An action list's bound expressions read auras, dots and cooldowns at each evaluation, and a sim evaluates them at
  each decision of each fight.
- Each evaluation finds an enemy's dots (`DotTracker.On`), an aura or dot by its name (`AuraContainer.FindActive`,
  Ardeos's `ITargetEffects.FindOn`) and an ability's cooldown state (`Ability.CanCast`). A lookup that reads a name's
  characters costs a hash or a comparison of the characters at each evaluation.

## Decision

- `DotTracker.On` reads an enemy's dot list from the enemy's slot for its tracker (`EnemyTarget.EffectTracker`,
  `EnemyTarget.TrackedEffects`).
- An aura or dot read takes its `AuraName` from the bind. `FindActive` tests each candidate's `AuraDef.AplName` against
  it by reference, and Ardeos's `FindOn` tests each dot's `DamageOverTime.AplName` by reference. A cooldown is found by
  its `CooldownId`, an index of the hero's cooldowns.
- The handles' share of the speed-up comes from these per-evaluation lookups, the aura and dot reads and the cooldown
  reads together.

## Measure

`simfell` in Release on `profiles/winter-reset/winter-reset_ardeos.simc`, `--dungeon Default`, 1,000 fights, one thread,
on one machine. Each build is a Release build of its commit's tree. One warm-up round of the three builds, then five
rounds, each the three builds in turn. The 18 JSON results are byte-identical.

| Build | Mean | Range |
| --- | ---: | --- |
| `upstream/main` 3b63153d | 36.40 s | 35.78 to 36.94 s |
| The first commit (dots by the enemy's slot) | 32.11 s | 31.75 to 32.39 s |
| The branch (the first commit and the handles) | 29.44 s | 29.18 to 29.60 s |

| Difference | Mean | In each round |
| --- | ---: | --- |
| The branch against `upstream/main` | 6.96 s (19.1%) | 6.55 to 7.36 s |
| The first commit against `upstream/main` | 4.29 s (11.8%) | 3.67 to 4.82 s |
| The branch against the first commit | 2.67 s (8.3%) | 2.15 to 3.03 s |

The slowest run of each build is faster than the fastest run of the build above it.

## Code

- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/DotTracker.cs`: `DotTracker.On`
- `src/FellowshipSim.Core/Domain/EnemyTarget.cs`: `EnemyTarget.EffectTracker`, `EnemyTarget.TrackedEffects`
- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraContainer.FindActive`, `AuraDef.AplName`
- `src/FellowshipSim.Core/Domain/AuraName.cs`: `AuraName`
- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundAura`, `BoundActiveDot`, `BoundEnemyAggregate`,
  `BoundCooldown`
- `src/FellowshipSim.Core/APL/Expressions/AuraLookup.cs`: `AuraLookup.On`, `AuraLookup.ExpiryAcross`
- `src/FellowshipSim.Core/Heroes/Ardeos/Ardeos.cs`: `Ardeos.FindOn`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.Cooldowns`, `Hero.FindCooldown`
- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.CooldownId`, `Ability.CanCast`
