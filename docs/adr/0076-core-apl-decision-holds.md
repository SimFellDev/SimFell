# 0076. A decision under a hold has only the actions marked for that hold

Status: Accepted

## Context

A decision runs when the hero is free to cast, and also while a hold runs: the global cooldown with the reaction after
it, or a cast or a channel. During a cast or a channel, a cast of an ability that does not ignore the global cooldown
ends the channel or is refused.

An auto attack swings on its own timer, between global cooldowns. Combat logs: the median time between swings is the
swing time over 1 + Haste for Mara (1.005 of it), Meiko (1.001), Helena (1.001), Xavian (1.000) and Gunde (1.000). With
swings at the end of a global cooldown alone, sims had 2.3 s of Mara's 1.5 s and 2.8 s of Meiko's 1.9 s.

## Decision

- `AplDecisionHold` names the hold of a decision. With no hold, every ability action is a candidate. During
  `AplDecisionHold.GlobalCooldown`, the candidates are the `use_off_gcd=1` actions and the auto attacks
  (`Ability.IsAutoAttack`). During `AplDecisionHold.Cast`, the
  candidates are the `use_while_casting=1` actions of abilities that ignore the global cooldown.
- `BoundAplAction.IsCandidate` applies that rule. Under `AplDecisionHold.Cast` it requires both `UseWhileCasting` and
  `Ability.IgnoresGcd`, because any other cast ends the channel or is refused.
- `AplProgram.TryAct` skips a list already running in the decision, so lists that name each other end. It skips an
  ability action that is no candidate for the hold, and a `switch_target` while a cast or a channel runs. Neither skipped
  action is in the decision trace.

## Code

- `src/FellowshipSim.Core/APL/AplDecisionHold.cs`: `AplDecisionHold`
- `src/FellowshipSim.Core/APL/AplProgram.cs`: `BoundAplAction.IsCandidate`, `AplProgram.TryAct`
