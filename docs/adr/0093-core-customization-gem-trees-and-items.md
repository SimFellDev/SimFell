# 0093. Gem trees, gem items and gem power follow the game data's gem records

Status: Accepted

## Context

Each gem colour's node values (Diamond, Ruby, Topaz and the others) come from the game data's gem-ability records.

A colour's tree has ten nodes. Nodes 1-5 are the rank I versions of the five slots. Nodes 6-10 are rank II, and each
replaces the rank I node of the same slot once unlocked. A node unlocks at its required gem power.

Gem power over 1500 counts toward the overcap bonus (effect 2469): Main Stat and Stamina Multiplicitive 1 +
`OvercapBonusPerPower` per point over it, summed over the colours.

A gem is a game data "gem" record with its colour and gem power. The game data "gem" records 22 to 51 are every gem. A hero
has 4 gem sockets across their gear (per the user), and the items holding them have no effect. Gear also rolls bonus gem
power of a colour. Combat logs: every `gemPowers` entry on an item equals one bonus's power (per the user). A colour's gem
power is its gems' and gear bonuses' power times the relics' gem power multiplier. Combat logs: Cf7npHNzRmALFJQy fight 1,
Amethyst with Covetous Greed.

## Decision

- `Diamond.AllNodes`, `Ruby.AllNodes`, `Topaz.AllNodes` and the other colours' `AllNodes` hold the gem-ability records'
  values.
- A node's values are `GemNode.Values` by `GemValue`, from `Gem.V`'s `GemNodeValue` entries, and `GemNode.Value` reads
  one. A node a gem has no model of is in `Gem.UnmodeledNodes`.
- `GemNode.Slot` is `(Node - 1) % 5 + 1`, and `GemNode.IsRankTwo` is `Node > 5`. `Gem.ActiveNodesAt` takes the highest
  `Gem.ActiveGemNodes` (5) nodes whose `RequiredPower` is at or below the gem power.
- `Gem.OvercapPower` (1500) and `Gem.OvercapBonusPerPower` hold the overcap bonus's threshold and rate.
- `GemItem.Sockets` (4) is the hero's socket count. `GemItem.GearBonusPower` is one gear bonus's gem power.
  `GemItem.All` lists the records 22 to 51, by size then colour. `GemItem.PowerByColor` sums each colour's gems and gear
  bonuses and multiplies the sum by the relics' gem power multiplier.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Gem.cs`: `GemNode`, `GemNode.Values`, `GemNode.Value`, `GemNode.Slot`,
  `GemNode.IsRankTwo`, `Gem.V`, `Gem.UnmodeledNodes`,
  `Gem.ActiveGemNodes`, `Gem.ActiveNodesAt`, `Gem.OvercapPower`, `Gem.OvercapBonusPerPower`
- `src/FellowshipSim.Core/Customization/Gems/GemValue.cs`: `GemValue`
- `src/FellowshipSim.Core/Customization/Gems/GemNodeValue.cs`: `GemNodeValue`
- `src/FellowshipSim.Core/Customization/Gems/GemItem.cs`: `GemItem`, `GemItem.Sockets`, `GemItem.GearBonusPower`,
  `GemItem.All`, `GemItem.PowerByColor`
- `src/FellowshipSim.Core/Customization/Gems/Diamond.cs`: `Diamond.AllNodes`
- `src/FellowshipSim.Core/Customization/Gems/Ruby.cs`: `Ruby.AllNodes`
- `src/FellowshipSim.Core/Customization/Gems/Topaz.cs`: `Topaz.AllNodes`
