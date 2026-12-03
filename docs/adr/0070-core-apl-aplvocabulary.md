# 0070. AplVocabulary classifies names against a built hero

Status: Accepted

## Context

The editor classifies each name of an action list by kind and marks a name the hero does not have. Gear building its
auras in `Bind` (a rank's stacks or modifiers) has those auras only once bound. A build part or a variable missing from
the build or the action list reads 0. An action's own values read the action's ability, as `AplParser` binds them.

## Decision

- `AplVocabulary._hero` is the hero `AplVocabulary.Classify` finds abilities on. A vocabulary read from JSON has the
  hero's names without the hero, so `AplVocabulary.Check` and `AplVocabulary.Classify` need a vocabulary from
  `AplVocabulary.For`.
- `AplVocabulary.For` binds glyphs, augmentations, relic passives and legendaries on a separate hero, so their auras are
  in the vocabulary.
- `AplVocabulary.Classify` classifies build parts and variables as `Named`, and an action's own values
  (`full_recharge_time`, `refreshable`) as `Named`.
- `AplTokenKind.Unknown` marks a path reading nothing the hero has. Such a path evaluates to 0, or to the first property
  of its scope.
- `AplVocabulary.RepeatableAbilities` has the abilities with a category, no cooldown and no cast requirement of their own
  (`Ability.CanCast` not overridden). They are ready at every decision. `AbilityCategory.None` marks an attack other
  abilities trigger.

## Code

- `src/FellowshipSim.Core/APL/AplVocabulary.cs`: `AplVocabulary._hero`, `AplVocabulary.For`, `AplVocabulary.Classify`,
  `AplVocabulary.Check`, `AplVocabulary.RepeatableAbilities`, `AplTokenKind.Unknown`
