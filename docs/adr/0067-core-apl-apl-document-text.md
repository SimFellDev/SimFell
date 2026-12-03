# 0067. AplDocument converts between action-list text and the editor's actions

Status: Accepted

## Context

The action-list editor holds actions with fields, and `AplDocument` converts them to and from action-list text. A
problem in a field is reported against that field. The editor writes `and`, `or` and `not`.

## Decision

- `AplDocument.Parse` attaches `#` lines to the action below them, and `#` lines after the last action to the last
  action. It formats expressions with `AplFormatter` in `AplOperatorStyle.Words`.
- `AplDocument.Write` puts exactly one space after `#`. `AplDocument.Parse` therefore removes one space only, and any
  further space is the comment's own indentation.
- `AplDocument.VariableOf` reads a variable action line with no name, or with an op outside `AplVariableOp`, so
  `AplDocument.Write` reports the problem against the variable field.
- `AplDocument.Write` requires a target expression for a `switch_target` action, with or without a written target
  selection, because the target of `switch_target` is the pick.
- `AplDocument.VariableArguments` leaves out the op when it is `Set`, and the default when it is 0, because each is the
  meaning of a variable line without it.
- `ListEdits.Open` reads lists and variables from the other lines only, because the line at the caret is still being
  written. Only a list name or a variable name reads them.

## Code

- `src/FellowshipSim.Core/APL/AplDocument.cs`: `AplDocument.Parse`, `AplDocument.Write`, `AplDocument.VariableOf`,
  `AplDocument.VariableArguments`
- `src/FellowshipSim.Core/APL/Editing/ListEdits.cs`: `ListEdits.Open`
