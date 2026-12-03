# 0215. The build keeps gem power before the relics' multiplier

Status: Accepted

## Context

- The engine applies Covetous Greed, the relics' gem power multiplier, to a build's gem power.

## Decision

- `BuildEditor.RecountGemPower` computes each colour's gem power from the sockets and the gear bonuses before the relics'
  multiplier. The build and its profile keep that value (`BuildEditor.Gem`).
- `BuildEditor.SheetGem` is a colour's gem power on the character sheet: the gear's power times the relics'
  `RelicPassive.GemPowerMultiplier`, rounded down as the engine does.
- The gem variants of `BuildFinders` use the power a sim gives each colour: the build's gem power times the relics'
  `GemPowerMultiplier`.

## Code

- `src/FellowshipSim.UI/Build/BuildEditor.cs`: `BuildEditor.RecountGemPower`, `BuildEditor.Gem`, `BuildEditor.SheetGem`
- `src/FellowshipSim.UI/Build/BuildFinders.cs`: `BuildFinders`
