# 0207. The damage pattern, party and fight settings editors

Status: Accepted

## Context

A tank's or a healer's Sim page edits the profile's `incoming_hit` lines and party members. An `incoming_hit` line has
no count key for a target of tank or all. A party member with a hero has that hero's role. Ancestral Surge - II
(`Sapphire`, `SpiritPointsBonus` 30) raises a build's Spirit to 130.

## Decision

- `PatternList.Default` is the built-in default list (the profile has no `incoming_hit` line), `Custom` is the
  profile's own `incoming_hit` lines, and `None` is `incoming_hit=none`.
- `IncomingHitRow.ReadOnly` is true for a line of the built-in default list (`PatternList.Default`). The row shows its
  values and has no field to change.
- `IncomingHitRow.PatternSpread` and `PatternIntervalSpread` are the damage pattern's spreads. An `IncomingHitKind` with
  no `Spread` or `IntervalSpread` of its own uses them.
- `IncomingHitRow.SetTarget` sets `Count` to 1 for a target of tank or all, because the `incoming_hit` line has no
  count key for them. Only `Random` and `NotTank` keep `Count`.
- `PartyMemberRow.SetHero` sets `Role` to null, because a member with a hero has that hero's role.
- `SettingLinesTabs.ShowFieldsTab` shows the fields tab, so a change from outside the text (an import) shows in the
  fields.
- `FightCards.MaxStartingSpirit` is 130, the most Spirit a fight can start with: a build with Ancestral Surge - II
  holds this much.

## Code

- `src/FellowshipSim.UI/Pages/PatternList.cs`: `PatternList`
- `src/FellowshipSim.UI/Pages/IncomingHitRow.razor`: `IncomingHitRow.ReadOnly`, `IncomingHitRow.PatternSpread`,
  `IncomingHitRow.PatternIntervalSpread`, `IncomingHitRow.SetTarget`
- `src/FellowshipSim.UI/Pages/PartyMemberRow.razor`: `PartyMemberRow.SetHero`
- `src/FellowshipSim.UI/Pages/SettingLinesTabs.razor`: `SettingLinesTabs.ShowFieldsTab`
- `src/FellowshipSim.UI/Pages/FightCards.razor`: `FightCards.MaxStartingSpirit`
