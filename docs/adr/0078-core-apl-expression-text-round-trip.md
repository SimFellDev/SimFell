# 0078. Action-list expressions read back as the same expression

Status: Accepted

## Context

The editor shows a condition as text and as rows (`AplCondition`), and writes it back as text. The text reads the same
after the editor writes it only when the parser's grammar and the formatter agree.

The grammar of `AplParser`:

- Every binary precedence level is left-associative. Comparisons chain to the left, so `a < b < c` is `(a < b) < c`.
- A looser operator is under a tighter one only in parentheses.
- A prefix operator binds to one primary: a value, a number, a group or another prefix operator. `not` therefore binds
  to one value, and a negated comparison or sum has parentheses: `not (worb >= 5)`.
- The product level has `*` for multiply, `%` for divide and `%%` for remainder, the SimulationCraft operator spellings.
  `BinaryOperator.Divide` and `BinaryOperator.Modulo` give 0 for a zero divisor.

## Decision

- `AplFormatter` keeps the parentheses written in the text (`GroupExpression`). It adds others only where `AplParser`
  needs them to read the expression back as the same expression.
- `AplFormatter` puts parentheses around any operator expression under a prefix operator.
- `AplFormatter` puts parentheses around a left operand that binds looser than its operator, and around a right operand
  that binds looser or equally (`a - (b - c)`).
- `AplCondition.Rows` keeps rows joined by `and` and `or` without parentheses in one group, terms joined by arithmetic
  without parentheses in one side, and comparisons without parentheses on one row. Written back with their joins and
  operators, they read the same as the text.
- `AplCondition.Compared` has the terms of the first side first, then each comparison after it.
- `AplCondition.AddTerms` keeps the terms in written order with each group's parentheses, so they read back as the same
  expression.
- `AplCondition.Term` reads a prefix operator with its one primary.

## Code

- `src/FellowshipSim.Core/APL/AplParser.cs`: `AplParser`
- `src/FellowshipSim.Core/APL/AplFormatter.cs`: `AplFormatter`
- `src/FellowshipSim.Core/APL/AplCondition.cs`: `AplCondition.Rows`, `AplCondition.Compared`, `AplCondition.AddTerms`,
  `AplCondition.Term`
- `src/FellowshipSim.Core/APL/Expressions/AplOperator.cs`: `BinaryOperator.Divide`, `BinaryOperator.Modulo`
