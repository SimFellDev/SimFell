# 0286. Glyph tests compare a hit or cooldown with the glyph against the same without it

Status: Accepted

## Context

- Each glyph's rank values are in its generated class under `src/FellowshipSim.Core/Generated/Codex/Glyph/`.
- The Monarch (glyph 705): "Your Major abilities gain [rank] Cooldown Acceleration. The bonus is increased by +0.1% for
  every 1% Haste you have, up to a maximum of 5%".
- The Mystic (glyph 706): "Your Power abilities gain [rank] increased power for every 3% Spirit you have, up to 50%
  Spirit".
- The Philosopher (glyph 709): "Your Major ability grants you +0.2% Haste, Expertise and Critical Strike for every [rank]
  Spirit you have, up to 50% Spirit, for 8 seconds".
- The Sinister (glyph 701): "Your Core abilities have [rank] increased Critical Strike chance and [rank] increased
  Critical Strike power".
- The Trickster (glyph 700): "Your Power abilities grant you [rank] increased Critical Strike chance for 4 seconds". The
  4 seconds run from the cast's start. The bare hero has no crit chance.
- The Vehement (glyph 712) counts a Basic cast once, whatever its hit count, and counts again from the eruption. Gunde's
  Double Strike hits twice per cast and Mara's Skittering Blades hits every enemy.
- Detonate hits a burning enemy alone.
- Frost Bolt's Anima triggers Frost Swallows.
- Fire Frogs' attacks are logged under their own effect (`FireFrogAttack.DamageEffectId`). The burn they leave is also
  named Fire Frogs.
- A Stealth Basic ability needs Stealth.

## Decision

- `GlyphMonarch` compares a cooldown's recovery rate with the glyph against the same cooldown's without it, at the same
  haste.
- `GlyphMystic` compares a hit with the glyph against the same hit without it, at the same Spirit. Its `FirstHit` helper
  casts Searing Blaze before Detonate.
- `GlyphMysticHealing` compares a heal or Luminous Barrier's shield with the glyph against the same without it.
- `GlyphPhilosopher` forces Spirit Refunds off.
- `GlyphSinister` runs each rule on every hero's Core ability at rank 4, and on Rime's at the other ranks. Its Bursting
  Swallows test calls `FillResources` before Frost Bolt. Its Fire Frogs test reads the ticks of
  `FireFrogAttack.DamageEffectId`.
- `GlyphTrickster` reads the hero's crit chance as the glyph's, and measures the 4 seconds from the cast's start.
- `GlyphVehement` runs every hero's Basic ability on 3 enemies and expects one count per cast. It casts Brooding Shadows
  before a Stealth Basic ability.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphMonarch.cs`: `GlyphMonarch`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphMystic.cs`: `GlyphMystic`, `GlyphMystic.FirstHit`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphMysticHealing.cs`: `GlyphMysticHealing`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphPhilosopher.cs`: `GlyphPhilosopher`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphSinister.cs`: `GlyphSinister`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphTrickster.cs`: `GlyphTrickster`
- `tests/FellowshipSim.Tests/Functional/Gear/Glyphs/GlyphVehement.cs`: `GlyphVehement`
