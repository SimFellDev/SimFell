# 0088. Diamond's Harmonious Soul, Tranquil Resolve and Stoic's Teachings follow the game data and logs

Status: Accepted

## Context

Harmonious Soul's tooltip reads "Each time an enemy you are in combat with is defeated, you gain Critical Strike, Haste,
Expertise and Spirit for a duration, stacking up to a maximum. When the duration of Harmonious Soul expires, you lose a
stack."

Effect 1959 "Harmounious Soul - Small" (the game's own spelling) comes from node 338's ability 1930. It has the modifiers
CritChance, Haste, Expertise and Spirit, each Additive `HarmoniousSoulStatPerStack` per stack, for
`HarmoniousSoulSeconds`. When its duration expires it loses one stack. Combat logs (4Ln6PQZCRzc7Wpta fight 78,
Rzg1nQNHpm2fhYtB fight 23): each loss restarts the duration. Effect 1960 "Harmounious Soul - Medium" comes from node 339's
ability 1931. It equals effect 1959 with more stacks. The log's effect 1960 gains its stacks at once.

Tranquil Resolve's tooltip reads "When you take Magic Damage you gain Tranquil Resolve". Effects 1927 and 1928 have
`duration` 6 and the modifiers MagicalIncomingDamageMultiplier MultiplyCompound 0.92 and 0.76 (1 minus the node's
DamageReduction). Combat logs, the 26 Sylvie slices of patch 0.5.1.0: with the replay's hero lacking the aura, Calamity
Rift's ticks after a gain read 1.087 of the log's damage after mitigation under 1927 (1 / 0.92; TV8Bqb42jdLnF1JY fight 5
at 357.533 and 360.537) and 1.316 under 1928 (1 / 0.76; T2qLPpmMkrAtJ9B1 fight 18 at 402.599 and 405.605). UNVERIFIED:
the 20 s lockout runs from the aura's application, and any landed Magic hit triggers it.

Stoic's Teachings is the active node of slot 2. Game data effects 1923 and 1924 are Armor Additive 40 and 120. A
combatantinfo's `armor` includes it: in the 56 whole-fight files, of 103 players with the node, 77 have exactly the gear's
Armor once it is taken off, and the other 26 have more (`StoicsTeachingsLogTests`).

## Decision

- `Diamond.HarmoniousSoulSmall` (effect 1959) and `Diamond.HarmoniousSoulMedium` (effect 1960) set
  `ExpiryRemovesOneStack`. `Diamond.BindHarmoniousSoul` applies the active rank's aura at each defeated enemy.
- `Diamond.NodesChanged` gives the rank II Harmonious Soul the stacks of the rank I one.
- `Diamond.TranquilResolveSeconds` (6) holds the duration of effects 1927 and 1928. `Diamond.TranquilResolveAura` gives
  each rank's aura its MagicalIncomingDamageMultiplier.
- `Diamond.BindTranquilResolve` applies the active rank's aura after a Magic hit lands, and the lockout
  (`Diamond.TranquilResolveCooldown`) starts with it. The hit itself has the full damage.
- `Diamond.StoicsTeachingsArmorAt` gives Stoic's Teachings' Armor at a gem power, 0 below 150.

## Code

- `src/FellowshipSim.Core/Customization/Gems/Diamond.cs`: `Diamond.HarmoniousSoulSmall`, `Diamond.HarmoniousSoulMedium`,
  `Diamond.BindHarmoniousSoul`, `Diamond.NodesChanged`, `Diamond.TranquilResolveSeconds`, `Diamond.TranquilResolveAura`,
  `Diamond.BindTranquilResolve`, `Diamond.TranquilResolveCooldown`, `Diamond.StoicsTeachingsArmorAt`, `Diamond.BindNode`
