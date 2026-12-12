# 0396. Ardeos's dots by an enemy's slot, and bound expressions' aura, dot and cooldown lookups by handle: an Ardeos sim 17% faster

Status: Accepted

## Context

- An action list's bound expressions read auras, dots and cooldowns at each evaluation, and a sim evaluates them at
  each decision of each fight.
- In `upstream/main` 3b63153d, `DotTracker.On` finds an enemy's dots in a dictionary by the enemy, with the last enemy
  cached. Each aura or dot read passes a slug string to `AuraContainer.FindActive`, and `FindActive` compares the slug
  with the slug and the key of each active aura (`AplSlug == slug || Key == slug`). Ardeos's `ITargetEffects.FindOn`
  compares the slug with each dot's `AplSlug`. `Ability.CanCast` finds its cooldown state in `Hero.Cooldowns` by the
  ability's name under `OrdinalIgnoreCase`, a hash of the name's characters at each check.

## Decision

- `DotTracker.On` reads an enemy's dot list from the enemy's slot for its tracker (`EnemyTarget.EffectTracker`,
  `EnemyTarget.TrackedEffects`). This is the pull request's first commit, "Ardeos dot lookups by an enemy's slot and
  interned dot names".
- An aura or dot read takes its `AuraName` from the bind. `FindActive` tests each candidate's `AuraDef.AplName` against
  it by reference, and Ardeos's `FindOn` tests each dot's `DamageOverTime.AplName` by reference. A cooldown is found by
  its `CooldownId`, an index of the hero's cooldowns.
- The handles' share of the speed-up comes from these per-evaluation lookups, the aura and dot reads and the cooldown
  reads together. The `AuraId` keys alone and the tally handles alone measure inside the runs' spread.

## Measure

`simfell` in Release on `profiles/winter-reset/winter-reset_ardeos.simc`, `--dungeon Default`, 1,000 fights, one thread,
on one machine. Each build is a `git archive` of its commit built with `dotnet build src/FellowshipSim.Cli -c Release`.
One warm-up round of the three builds, then six rounds, each the three builds in turn. The 18 JSON results are
byte-identical.

| Build | Mean | Range |
| --- | ---: | --- |
| `upstream/main` 3b63153d | 35.89 s | 35.09 to 36.51 s |
| The first commit (dots by the enemy's slot) | 31.67 s | 31.23 to 32.53 s |
| The branch (the first commit and the handles) | 29.63 s | 29.00 to 30.51 s |

| Difference | Mean | In each round |
| --- | ---: | --- |
| The branch against `upstream/main` | 6.26 s (17.4%) | 4.58 to 7.25 s |
| The first commit against `upstream/main` | 4.22 s (11.8%) | 3.37 to 4.83 s |
| The branch against the first commit | 2.04 s (6.4%) | 1.21 to 2.77 s |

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
