# 0396. Bound expressions' aura, dot and cooldown lookups by handle: an Ardeos sim 6 to 10% faster

Status: Accepted

## Context

- An action list's bound expressions read auras, dots and cooldowns at each evaluation, and a sim evaluates them at
  each decision of each fight.
- In the base build (9648083a), each aura or dot read passes an interned slug string to `AuraContainer.FindActive`.
  `FindActive` compares the slug with the slug and the key of each active aura (`AplSlug == slug || Key == slug`).
  Ardeos's `ITargetEffects.FindOn` compares the slug with each dot's `AplSlug`. `Ability.CanCast` finds its cooldown
  state in `Hero.Cooldowns` by the ability's name under `OrdinalIgnoreCase`, a hash of the name's characters at each
  check.
- The measure is `simfell` in Release on `profiles/winter-reset/winter-reset_ardeos.simc`, `--dungeon Default`, 1,000
  fights, one thread. The JSON results of every pair of builds are byte-identical.

## Decision

- An aura or dot read takes its `AuraName` from the bind. `FindActive` tests each candidate's `AuraDef.AplName` against
  it by reference, and Ardeos's `FindOn` tests each dot's `DamageOverTime.AplName` by reference. A cooldown is found by
  its `CooldownId`, an index of the hero's cooldowns.
- The speed-up comes from these per-evaluation lookups, the aura and dot reads and the cooldown reads together. No
  profile separates the two.

| Builds | Runs | Base 9648083a | Typed lookups | Difference |
| --- | --- | --- | --- | --- |
| Base and the aura, dot and cooldown handles (48f41182), alternating | 9 pairs | 34.32 s (32.26 to 35.75 s) | 30.79 s (29.58 to 31.75 s) | 2.31 to 5.16 s faster in each pair, mean 3.53 s (10.3%) |
| Base, 48f41182 and the tally handles (78acbaa9), in turn | 6 rounds | 32.14 s (31.56 to 32.79 s) | 48f41182 29.82 s (29.02 to 31.03 s), 78acbaa9 29.79 s (29.34 to 30.59 s) | 78acbaa9 1.23 to 2.95 s faster in each round, mean 2.35 s (7.3%) |
| Base and the branch with conventions 1 to 4 (67da8035), alternating | 6 pairs | 32.31 s (31.12 to 33.15 s) | 30.21 s (29.30 to 31.41 s) | 1.30 to 3.58 s faster in each pair, mean 2.10 s (6.5%) |

- The slowest run of the typed lookups is faster than the fastest run of the base in the first two sets.
- `AuraId` keys alone (9c7606f8) measure inside the base runs' spread, and the tally handles (78acbaa9 against
  48f41182, a mean of −0.04 s) measure inside both builds' spread.

## Code

- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraContainer.FindActive`, `AuraDef.AplName`
- `src/FellowshipSim.Core/Domain/AuraName.cs`: `AuraName`
- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundAura`, `BoundActiveDot`, `BoundEnemyAggregate`,
  `BoundCooldown`
- `src/FellowshipSim.Core/APL/Expressions/AuraLookup.cs`: `AuraLookup.On`, `AuraLookup.ExpiryAcross`
- `src/FellowshipSim.Core/Heroes/Ardeos/Ardeos.cs`: `Ardeos.FindOn`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.Cooldowns`, `Hero.FindCooldown`
- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.CooldownId`, `Ability.CanCast`
