# 0314. Talent smoke tests sim each talent on one imported character, one thread a run

Status: Accepted

## Context

- `Fixtures/mara_character.json` is the Mara of report Fc8v6yWxD14GQMnV fight 19 (player Culex), as the replay imported
  it.
- `Fixtures/meiko_character.json` is the Meiko of report 7Zmfx9gq6HjvThzc fight 2 (Empyrean Sands), as the replay imported
  it. The profile in data/profiles/Meiko is the imported character of the same fight.
- With Mara's full action list a talent's extra Energy changes what is cast, and the total Energy gained can fall.
- Plain Backstab cannot be used in Stealth. A list of Brooding Shadows and Backstab alone casts nothing after the first
  Brooding Shadows.
- Near Mara's Energy cap a talent's Energy pushes other Energy gains over it.
- FellowSimc's Hemotoxin lines (apl/mara/mara.simc) have no bleed test: a Hemotoxin stack is the line's condition, and
  each cast uses one stack.

## Decision

- `MaraTalentSmokeTests` and `MeikoTalentSmokeTests` run APL sims with each talent and legendary on the fixture's
  character. Each check is that the talent is imported and its effect shows: its aura is gained (on Meiko or an enemy she
  hits) or its damage is dealt.
- `MaraTalentSmokeTests.StarvingApl` casts Brooding Shadows, then Stealth Backstab, then Backstab, as often as they come
  up. Energy runs out, so a talent's Energy is never lost to the cap and the rotation stays the same with the talent.
- `MaraTalentSmokeTests.Run` counts Energy gained under `EnergyGained`, Energy past the cap included
  (`Hero.OnResourceOverflow`).
- `MaraTalentSmokeTests.Run` and `MeikoTalentSmokeTests.Run` run `MonteCarloSimulator` at `degreeOfParallelism` 1. The
  simulator's hero factory returns the one hero `Run` created, and that hero cannot be shared across threads.
- A sim's enemies never fall to the health threshold of Maiden's Doom, so
  `MaraTalentSmokeTests.Maidens_Doom_Raises_Maiden_Of_Death_Against_Low_Enemies` checks `MaidenOfDeath.DamageAgainst` on a
  constructed enemy below the threshold (20 of 100 health) and on one above it (90 of 100).
- `MaraTalentSmokeTests.Hemotoxin_Bursts_On_The_Default_List`: the single-target Hemotoxin line of Mara's default list
  reaches the burst.
- `MeikoTalentSmokeTests`' tree test covers Resonance of Earth, Stone Guard, Debilitating Vortex, Slipstream, Earthbourne,
  Harmonic Residual, Shattering Obelisk and Peacefield. Its action list builds Earthfall and Stormfall in turn (Rising
  Earth while Shatter Earth's cooldown has more than 22 seconds left), so both paths run on any number of enemies.
- `MeikoReplayTests` writes the imported character of 7Zmfx9gq6HjvThzc fight 2 to the file `MEIKO_CHARACTER_JSON` names,
  the source of `Fixtures/meiko_character.json`. `MEIKO_PROFILE` names a file for the same character as a `.simc` profile,
  less the augmentations and glyphs the catalog does not have.

## Code

- `tests/FellowshipSim.Tests/MaraTalentSmokeTests.cs`: `MaraTalentSmokeTests`, `MaraTalentSmokeTests.StarvingApl`,
  `MaraTalentSmokeTests.Run`, `MaraTalentSmokeTests.Hemotoxin_Bursts_On_The_Default_List`,
  `MaraTalentSmokeTests.Maidens_Doom_Raises_Maiden_Of_Death_Against_Low_Enemies`
- `tests/FellowshipSim.Tests/MeikoTalentSmokeTests.cs`: `MeikoTalentSmokeTests`, `MeikoTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/MeikoReplayTests.cs`: `MeikoReplayTests`
- `tests/FellowshipSim.Tests/Fixtures/mara_character.json`, `tests/FellowshipSim.Tests/Fixtures/meiko_character.json`
