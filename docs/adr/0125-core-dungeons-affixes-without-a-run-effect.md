# 0125. Affixes with an empty Begin

Status: Accepted

## Context

Some modelled dungeon affixes have no effect on a dungeon fight's enemies, damage or healing:

- Asha's Regret, dungeon affix 6: "Dungeons have a Time Limit." Its effect 20 changes no enemy, damage or healing.
- Shadow Lord's Trial, dungeon affix 19: Shadow Orbs and an Emissary of the Shadow Lord. The Emissary and Shadow's Defeat
  are not part of a dungeon's text.
- Vayr's Legacy, dungeon affix 4: "Enemies have learned New Abilities." The affix has no effect and no ability of its
  own. The abilities are creature slots gated by the difficulty (`DifficultyUnlocked`), and a creature's slots have the
  gate.

## Decision

- `AshasRegret.Begin`, `ShadowLordsTrial.Begin` and `VayrsLegacy.Begin` do nothing, and the run's enemies are
  unchanged.
- Asha's Regret's limit is the dungeon text's `time_limit`.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/AshasRegret.cs`: `AshasRegret.Begin`
- `src/FellowshipSim.Core/Dungeons/Affixes/ShadowLordsTrial.cs`: `ShadowLordsTrial.Begin`
- `src/FellowshipSim.Core/Dungeons/Affixes/VayrsLegacy.cs`: `VayrsLegacy.Begin`
