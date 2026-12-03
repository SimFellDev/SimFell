# 0214. GearFit checks a build's enchants as a max flow over the gear pieces

Status: Accepted

## Context

The rules come from the user and from the combat logs of 89 players on patch 0.5.0.0:

- No item holds more than `EnchantSlots.MostOfAKindPerPiece` enchants of one kind.
- Aspects, sigils and glyphs go on head, shoulders, chest, back, hands, waist and feet alone. The legendary takes one of
  those pieces.
- Every piece holds `EnchantSlots.SlotsPerPiece` enchants.
- The `EnchantSlots.ArmorPieces` armor pieces take any kind. The `EnchantSlots.OtherPieces` other pieces take stat
  enchants and gem power bonuses alone.
- A weapon's tree takes aspects, sigils and stat enchants (`EnchantSlots.WeaponAspects`, `EnchantSlots.WeaponSigils`,
  `EnchantSlots.WeaponStatEnchants`). Per the user, the tree never takes two of the same enchant.
- Protective enchants are not on gear.

## Decision

- `GearFit.Fits` builds a flow network of ten nodes: the source, one node per kind of `GearFit.Kinds`, the armor, the
  other pieces, the weapon's tree and the sink. The source gives each kind its count. A build fits when the maximum
  flow (Edmonds-Karp, `GearFit.MaxFlow`) equals the sum of the counts. Stat enchants and gems reach the other pieces as
  well as the armor, so they fill the other pieces first and only the rest goes on armor.
- The weapon's tree capacity for a kind is the smaller of `GearFit.WeaponLimit` and the number of different enchants of
  that kind the build has, because the tree takes one of each different enchant at most.
- Without the different-ones counts (`distinct` null), `GearFit.Distinct` gives every kind `int.MaxValue / 2`, and the
  weapon takes any.
- `GearFit.IndexOf` throws for a protective enchant.

## Code

- `src/FellowshipSim.UI/Build/GearFit.cs`: `GearFit.Fits`, `GearFit.Room`, `GearFit.Distinct`, `GearFit.MaxFlow`
