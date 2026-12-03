# 0355. SpiritedVortex runs one hasted vortex at a time, with an internal aura for the enhanced dodge

Status: Accepted

## Context

- Combat logs (27 fights) have a vortex hit on every enemy at the cast, then every 1.17 to 1.78 s with the Haste of the
  moment.
- A vortex starts from the finisher and from Will of Stone's Shatter Earth, and a new vortex ends the one before.
- The vortex actor's SetByCaller.DodgeChance is 0.15 × DodgeChanceScale (game data `Prepare Spawning of Actor` 1177 to
  1318). Warden of the Temple's "its Dodge Bonus is increased to +30%" is the row's DodgeChanceScale value 2. The log
  shows the vortex's one effect, 1570.
- In a replay the enemies' hits are the log's.
- A `SpiritedVortex` instance lives across iterations, and a vortex of an earlier iteration has its clock past the
  current iteration's.

## Decision

- `SpiritedVortex.Activate` stops the active vortex when its start time is not after the current time, then starts a
  new one with `PeriodicEffect.BeginHasted` over `AbilityPeriod`, ticking at the cast. A vortex with a later start time
  is left over from an earlier iteration.
- `SpiritedVortex.NextDodgeScale` is 1 for a normal vortex and 2 for a vortex Warden of the Temple enhances.
  `WardenOfTheTemple.Bind` sets it to
  `Constants.TalentConsumedBuffsToDefensiveBuffDurationalAoeDamageBuffDodgeChanceMultiplier` (2).
- `SpiritedVortex.EnhancedDodge` is an internal aura adding DodgeChance 0.15 × (NextDodgeScale − 1) for the vortex's
  30 s on top of `Buff`. `Activate` applies it when `NextDodgeScale` is above 1, removes it otherwise, and sets
  `NextDodgeScale` back to 1.
- `SpiritedVortex.Enfeeble` puts `Enfeebled` on each enemy a vortex hit strikes. The aura changes no hit in a replay.

## Code

- `src/FellowshipSim.Core/Heroes/Meiko/Abilities/SpiritedVortex.cs`: `SpiritedVortex.Activate`,
  `SpiritedVortex.NextDodgeScale`, `SpiritedVortex.EnhancedDodge`, `SpiritedVortex.Enfeeble`
- `src/FellowshipSim.Core/Heroes/Meiko/Talents/WardenOfTheTemple.cs`: `WardenOfTheTemple.Bind`
