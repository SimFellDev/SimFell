# 0292. SigilHuntersFocus lists every ability of every hero with its Hunter's Focus result

Status: Accepted

## Context

Hunter's Focus (sigil 42) tooltip: targeted offensive abilities grant 4 / 8 / 12 / 16 Haste rating (ranks 1 to 4) for 8 seconds, stacking
up to 5 times, lost when a targeted offensive ability is used on any other enemy. A rating point is 0.16%. A targeted offensive ability is
a hero ability cast on a selected enemy. An aura's stacks are kept under its name and under its effect ID.

## Decision

- `SigilHuntersFocus.FocusedHaste` names the buff by its name, "Trait : Focused Haste", and by `HuntersFocus.BuffEffectId`.
- `SigilHuntersFocus.Hunters_Focus_Comes_From_Targeted_Offensive_Abilities_Only` has a row for every ability, with `false` for ground casts
  (Fire Ball, Apocalypse, Leap Smash, Raging Tempest), targetless abilities, Control abilities, interrupts, movement abilities (Stalker Step
  included), auto-attacks and effects that are not casts (Frost Swallows).
- Abilities every hero has (relic abilities, Mount, Making Camp, weapon abilities) have rows on Rime alone, and also on Xavian when they need
  Mana. `SigilHuntersFocus.Every_Ability_Is_Checked_For_Hunters_Focus` reads the rows of Rime and Xavian for them.
- `SigilHuntersFocus.Prepare` sets up each ability's requirement:
  - Detonate (Ardeos) hits a burning enemy alone, so Searing Blaze comes first.
  - Chain Lightning needs Thunder Call cast first.
  - Culling Strike needs an enemy at 30% health or less.
  - Stealth Backstab and Stealth Skittering Blades need Stealth, from Brooding Shadows.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Sigils/SigilHuntersFocus.cs`: `SigilHuntersFocus.FocusedHaste`, `SigilHuntersFocus.Hunters_Focus_Comes_From_Targeted_Offensive_Abilities_Only`, `SigilHuntersFocus.Prepare`, `SigilHuntersFocus.Every_Ability_Is_Checked_For_Hunters_Focus`
