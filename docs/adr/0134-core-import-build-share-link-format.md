# 0134. Build share links encode game IDs as Exp-Golomb bits

Status: Accepted

## Context

A share link has the form `{site}build#{hero}.{code}.{name}`, for example
`https://simfelldev.github.io/build#elarion.YSFs…llqw.Iunno`. The hero is its name in lower case. The name is the build's
name, escaped as URL data. A link without a name takes the hero's name.

A link keeps working as the game and the engine gain content only when the code holds game IDs. A position in one of the
engine's lists changes when content is added.

Chat apps drop a final dot from a link.

The usual relics, legendaries and weapons have IDs near Orb of Hidden Riches (5921), Elarion's leggings (5898) and Asha's
Chronoshift (1558). The dungeon items have IDs from 5800 to 6010; Harbinger of Winter's Furs is 5898.

## Decision

- The code is bits as URL-safe base 64, with 0 bits padding the last character. Numbers are Exp-Golomb (EG) of a given
  order, and a list's count is order 0. `BitWriter.ExpGolomb` writes the code of order k for v as v + 2^k in binary, after as
  many 0 bits as that binary has bits beyond k + 1.
- Version 1: EG0 the version, then 3 bits: values in thousandths, stats from an old profile, max health given. Then the
  primary stat, stamina, armor and the crit, haste, expertise and spirit ratings, each EG7 (EG17 in thousandths), then max
  health when given, EG14 (EG24).
- Each list is sorted by game ID: its count, then each item's ID as its gap from the one before (the first's gap from 0),
  then the item's contents. The lists in order: talents; augmentations and glyphs, each with its rank less 1 (EG0); gem
  power by colour, each with its power (EG9, EG19); socketed gems; gear gem bonuses by colour, each with its count (EG0);
  stat enchants, each with its rating (EG3) and its count (EG0, 0 for none).
- Relic 1, relic 2, the legendaries (after their count) and the weapon ability follow. Each is 0 for none, otherwise
  1 + the zigzag of its ID less `BuildShareLink.RelicBase` (5921), `BuildShareLink.LegendaryBase` (5898) or
  `BuildShareLink.WeaponBase` (1558), EG1. A legendary is never none, so it has no 1 +.
- Version 2 adds the gear worn: its count, then each piece in slot order: its `GearSlot` (EG0), the zigzag of its item ID
  less `BuildShareLink.GearBase` (5900, EG6) and its tempers (EG2).
- Any ID is written. The bases make the usual IDs short: a close ID costs few bits, so most of a code is the build's stats
  and gem power.
- `BuildShareLink.Code` writes a build with no gear worn as version 1, which has no gear list. A link made before gear
  existed therefore produces the same link again.
- `BuildShareLink.MaxListItems` is 64. A list longer than 64 items is not a build, and reading it throws
  `FormatException`.
- `BuildShareLink.Create` escapes a final dot of the escaped build name as `%2E`.

## Code

- `src/FellowshipSim.Core/Import/BuildShareLink.cs`: `BuildShareLink.Create`, `BuildShareLink.Code`,
  `BuildShareLink.TryRead`, `BuildShareLink.RelicBase`, `BuildShareLink.LegendaryBase`, `BuildShareLink.WeaponBase`,
  `BuildShareLink.GearBase`, `BuildShareLink.MaxListItems`, `BitWriter.ExpGolomb`
