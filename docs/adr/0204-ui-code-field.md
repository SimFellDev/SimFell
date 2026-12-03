# 0204. CodeField is a CodeMirror editor coloured by the engine's check

Status: Accepted

## Context

- The CodeMirror editor's text has "\n" line breaks alone, and the check's token offsets count them.
- Action-list conditions are written with 'and', 'or' and 'not'.

## Decision

- The text of `CodeField` belongs to `codeField.js`: the component sends it a new value and receives each edit
  (`CodeField.Input`).
- Typing a name or a '.', or Ctrl+Space, opens the completion list (`CodeField.Complete`). Enter or Tab writes the pick
  in place of the part at the caret. A pick with parts after it is written with its '.', and the list opens again on
  those parts.
- With `Lines`, Enter starts a new line, the list's check colours the text and `ListEdits` completes it.
- `CodeField.Text` normalises line breaks to "\n".
- `CodeField.Blur` writes '&', '|' and '!' as their words on leaving the field (`AplExpressionCheck.InWords`).
- `HighlightMarks` is the token-class data for `codeField.js`: each mark is three numbers in `Marks` (start, length,
  index into `Classes`). `ErrorAtEnd` is true for a parse error at the end of the text.
- `HighlightSegment.Of` makes the character at a parse error its own segment, and a parse error at the end of the text
  is a space segment.

## Code

- `src/FellowshipSim.UI/Apl/CodeField.razor`: `CodeField.Input`, `CodeField.Complete`, `CodeField.Text`,
  `CodeField.Blur`
- `src/FellowshipSim.UI/Apl/HighlightMarks.cs`: `HighlightMarks`
- `src/FellowshipSim.UI/Apl/HighlightSegment.cs`: `HighlightSegment.Of`
