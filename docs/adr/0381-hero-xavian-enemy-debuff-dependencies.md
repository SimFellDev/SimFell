# 0381. Auras on Xavian that follow a debuff on the attacking enemy

Status: Accepted

## Context

Two of Xavian's debuffs on enemies give him an aura against that enemy through the debuff's `CRActorDependencyComponent`:

- Blinded (effect 2555) gives Xavian Parry chance against the blinded enemy's hits. The combat log has no event for this
  Parry chance on Xavian.
- Sunburn (effect 2660) gives Xavian effect 2659 (`..._AddsDot_SelfReducedDamage`) against the burning enemy:
  IncomingDamageMultiplier × `Constants.AtTargetInstantAoeTalentAddsDotDotOutgoingDamageMultiplier`, MultiplyCompound, on
  that enemy's hits on him. The log has no event of it.

## Decision

- `Xavian.EnemyAuraDependencies` pairs each enemy debuff with the aura on Xavian. As each enemy hit on him begins
  (`Hero.OnIncomingHit`), `Xavian.FollowEnemyAuras` gives the aura the attacker's stacks of the debuff, at most the aura's
  most stacks.
- `Xavian.BlindedParry` is an internal aura (`AuraDef.Internal`) with `BlindingSlash.BlindedMaxStacks` stacks of
  `Xavian.BlindedParryChance` Parry chance, paired with `BlindingSlash.Blinded`.
- `SolarBurn.SelfReduction` is an internal aura paired with Sunburn's debuff in `SolarBurn.Bind`.

## Code

- `src/FellowshipSim.Core/Heroes/Xavian/Xavian.cs`: `Xavian.EnemyAuraDependencies`, `Xavian.FollowEnemyAuras`, `Xavian.BlindedParry`
- `src/FellowshipSim.Core/Heroes/Xavian/Talents/SolarBurn.cs`: `SolarBurn.SelfReduction`, `SolarBurn.Bind`
