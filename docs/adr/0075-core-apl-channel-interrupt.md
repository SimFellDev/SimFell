# 0075. interrupt_if stops a channel as SimulationCraft's select_action does

Status: Accepted

## Context

`interrupt_if` follows SimulationCraft. There, a channel stops when its action's interrupt condition is true and
`select_action`, run with the channel's action as context, finds a ready action before the channel's own line.

## Decision

- `AplProgram.TryInterrupt` stops the hero's channel (`SimulationContext.InterruptChannel`) when the action that started
  it has an `interrupt_if` true at the channel's target and an ability action above that action's line is ready to cast.
  Without `interrupt_immediate=1`, the check runs only right after a tick of the channel, once the global cooldown has
  ended.
- `AplProgram.ReadyAbove` is `select_action` with the channel's action as context. Its answer is the first ready ability
  action of the decision, as at the top of a decision with no hold, when that action is before the channel's own line.
  A list action enters its list as a decision does. A variable action is left to the decision after the interrupt, so
  the scan changes no variable.

## Code

- `src/FellowshipSim.Core/APL/AplProgram.cs`: `AplProgram.TryInterrupt`, `AplProgram.ReadyAbove`
