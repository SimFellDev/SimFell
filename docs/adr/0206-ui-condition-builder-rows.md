# 0206. The condition builder's rows hold more than the action-list text

Status: Accepted

## Context

- A term with no value picked, empty parentheses, a row with no picked term on its left, a group with no such row and a
  function argument with no such row exist in the builder alone. The action-list text has what is picked.
- In action-list text, 'not' binds to one value.
- Aliases share a name: "Winter Orbs" is both `worb` and `winter_orbs`.

## Decision

- `ConditionBuilder.IsComplete` is false for a row or term the text has no part for, and `ConditionBuilder.Text` writes
  complete rows and terms alone.
- `ConditionBuilder.Text` writes a negated comparison or arithmetic row as "not (value)". A comparison with no terms on
  its side yet compares to 0.
- `ConditionBuilder.NameLabel` shows a name shared by several slugs with its slug in parentheses.
- `ConditionField._built` holds the rows the builder last wrote, with their text. `ConditionField.Rows` uses those rows
  for text the builder wrote itself, has the engine read any other text into rows, and is null for text that does not
  parse.
- `ConditionField._picks` counts picks on the add select, so each pick renders a new select with no value shown.
- `ConditionField.ToggleGroup` finds a group in a cloned copy of the rows by its index in `ConditionBuilder.Groups`; the
  index is the same in the copy.
- `ConditionTerm.Prefix` holds the prefix operators '!' and '-', outermost first, and is null for a term with none.
- `ValuePick.Kind` is a kind id with `Name` its slug, or `ConditionBuilder.NumberKind`, `ConditionBuilder.GroupKind` or
  `ConditionBuilder.FunctionKind` (`Name` is the function name). A prefix pick sets `Prefix`.
- A `ConditionField` row's fields wrap under each other, so a narrow row keeps its join and 'not' controls in place.
- The 22px group-start and group-end controls are opaque and hide the group's border line behind them.
- `NumberField`'s input has left-aligned text, matching the condition's text, in place of `app.css`'s right-aligned
  number style.

## Code

- `src/FellowshipSim.UI/Apl/ConditionBuilder.cs`: `ConditionBuilder.IsComplete`, `ConditionBuilder.Text`,
  `ConditionBuilder.NameLabel`
- `src/FellowshipSim.UI/Apl/ConditionField.razor`: `ConditionField._built`, `ConditionField._picks`,
  `ConditionField.Rows`, `ConditionField.ToggleGroup`
- `src/FellowshipSim.UI/Apl/ConditionField.razor.css`: the group-start and group-end controls
- `src/FellowshipSim.UI/Apl/ConditionTerm.cs`: `ConditionTerm.Prefix`
- `src/FellowshipSim.UI/Apl/ValuePick.cs`: `ValuePick.Kind`
- `src/FellowshipSim.UI/Apl/NumberField.razor.css`: the input
