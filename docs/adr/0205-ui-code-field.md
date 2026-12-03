# 0205. codeField.js owns the code editor's text

Status: Accepted

## Context

The code editor is CodeMirror, and C# checks its text. `SimcProfileTokens` offsets count `\n` line breaks. A text C#
sends, such as the builder's, is the program's change, and CodeMirror's own theme sets its styles.

## Decision

- `codeField.js` sets the editor's text itself alone. C# sends a new value with `setValue`, and each edit goes to C# as
  one `Input` call. C# sends the colours of each check with `highlight` and completes the part at the caret.
- The `fromComponent` annotation marks a change made by C#, and C# gets no `Input` call for it.
- Token colours move with the text on each edit. The text before and after the edit keeps its colours until the next
  check replaces them.
- `setValue` writes the text as one change, so the caret and the colours outside it stay. Undo takes back the user's
  edits alone: a text from C# is not in the history.
- `ProfileLinesField` edits setting lines of a sim profile in CodeMirror through `codeField.js`. The component sends it a
  new value and receives each edit. Enter starts a new line.
- `ProfileLinesField.OnChange` reports each edit's text with its problems, and the owner accepts a text only when it has
  no problems.
- `ProfileLinesField` normalises text to `\n` line breaks alone, because the `SimcProfileTokens` offsets count them.
- The `.tok-<kind>` classes in `design-system.css` colour action list and expression tokens. `<kind>` is the
  `AplTokenKind` value in lower case (`TokenText` and `Highlight`). `tok-error` marks the part of the text at a parse
  error.
- The `.code-field` editor styles in `design-system.css` select CodeMirror markup. The `body` prefix in each selector
  puts the rules above CodeMirror's own theme.

## Code

- `src/FellowshipSim.UI/wwwroot/apl/codeField.js`: `setValue`, `highlight`, `fromComponent`
- `src/FellowshipSim.UI/Shared/ProfileLinesField.razor`: `ProfileLinesField`, `ProfileLinesField.OnChange`
- `src/FellowshipSim.UI/wwwroot/css/design-system.css`: `.tok-<kind>`, `.code-field`
