# 0311. StepVerbs read and set a step fight's state at the fight's current time

Status: Accepted

## Context

- A cooldown can speed up while a test waits on it.
- The game deals some hits to an enemy it picks at random (a Fire Frog's leap). A test of such a hit needs exactly one of
  them on one enemy.
- A step fight starts with the hero's boss-only auras (Blessing of the Conqueror) on and with no boss flag set.
- The debuffs with no declared `AuraDef` (Ardeos's damage over time effects) have only their in-game name.
- The engine adds Elarion's Focus regeneration once every 0.1 seconds. Between two of those ticks the regenerated Focus is
  held back from the resource.
- A crit chance above 1 makes every hit a grievous crit.

## Decision

- `StepVerbs.CastWhenReady` waits the ability's remaining cooldown, reads the remaining cooldown again after each wait, and
  casts once the ability is ready. A test casting one ability again and again (twenty critical strikes of Tariq's Heavy
  Strike) uses it.
- `StepVerbs.HitWith` calls `Ability.DealDamage` on the target: the damage call of the game's own source of that hit. The
  hit and everything it triggers (a burn it leaves) take place, with no cast. A test uses it only for a hit the game deals
  to a randomly picked enemy.
- `StepVerbs.Boss` sets the fight's `Boss` flag and every enemy's `IsBoss`, and applies or removes each of the hero's
  `BossAuras`. A test of a boss rule calls it first, with either value.
- `StepVerbs.HasDebuff` matches a debuff on the enemy by its in-game name ("Searing Blaze", "Shimmer").
- `StepVerbs.Amount` and `StepVerbs.Set` call `SettleRegeneration` first. For Elarion's Focus it calls
  `Elarion.RegenerateFocus` at the current time, so `Amount` reads the Focus a cast would read, and `Set` writes over
  regeneration counted up to now.
- `StepVerbs.CritChance` is the hero's crit chance against the default target now, as a fraction: the chance a hit rolls.

## Consequences

A misspelled debuff name in `StepVerbs.HasDebuff` reads as false, so a test expecting the debuff gone also passes on a
typo.

## Code

- `tests/FellowshipSim.Tests/Functional/Harness/StepVerbs.cs`: `StepVerbs.CastWhenReady`, `StepVerbs.HitWith`,
  `StepVerbs.Boss`, `StepVerbs.HasDebuff`, `StepVerbs.Amount`, `StepVerbs.Set`, `StepVerbs.SettleRegeneration`,
  `StepVerbs.CritChance`
