# 0198. The action-list editor skips renders and caches checks of long lists

Status: Accepted

## Context

- A list read from the action-list text gives the editor new lists, and the card renders every `ActionItem` again.
- A long action list's check has thousands of tokens.
- A text edit changes nothing else on `ActionListsCard`, and `CodeField` renders itself.
- An open action's details and a list action's warning depend on the editor's lists.
- Each edit of a whole action list makes a new text.
- A WebView without `field-sizing` support shows the `ActionItem` comment field one row per line.

## Decision

- `ActionItem.ShouldRender` keeps the values of its last render in `_drawn`: the action, its index, `Open`, `DragFrom`,
  the list's action count, the lists and the vocabulary. A render from the parent with the same values is skipped. The
  lists are part of `_drawn` only for an open action and a list action.
- `ActionListsCard.ShouldRender` skips the render a text edit's callback asks for (`_keystroke`).
- `CodeField.Problems` keeps the problems of the last check in `_problems`, by reference to the check.
- `HighlightSegment.Html` builds one HTML string for the whole text, so one string sets every token at once.
- `ConditionField.ReadRows` converts a check to rows once per check, cached in `_readRows` by reference, so a group
  keeps one row instance between renders.
- `ExpressionChecks.GetList` has no cache: every call asks the engine again.
- The `ActionItem` comment field has `field-sizing: content`, so it is as tall as its wrapped lines.

## Code

- `src/FellowshipSim.UI/Apl/ActionItem.razor`: `ActionItem.ShouldRender`, `ActionItem._drawn`
- `src/FellowshipSim.UI/Apl/ActionItem.razor.css`: the comment field
- `src/FellowshipSim.UI/Apl/ActionListsCard.razor`: `ActionListsCard.ShouldRender`, `ActionListsCard._keystroke`
- `src/FellowshipSim.UI/Apl/CodeField.razor`: `CodeField.Problems`
- `src/FellowshipSim.UI/Apl/HighlightSegment.cs`: `HighlightSegment.Html`
- `src/FellowshipSim.UI/Apl/ConditionField.razor`: `ConditionField.ReadRows`
- `src/FellowshipSim.UI/Apl/ExpressionChecks.cs`: `ExpressionChecks.GetList`
