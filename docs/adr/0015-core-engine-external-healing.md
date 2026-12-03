# 0015. External healing's default interval is the logs' median time to an outside heal on the tank

Status: Accepted

## Context

`tools/measure-external-healing-interval.cs` measures, in combat logs, the seconds from a hit on the tank with a health
loss (max(`amount` − `absorbed`, 0)) above 0 to the next heal on the tank from another player with `amount` above 0. The
median over 3,636 such hits of six tank slices is 0.171 s. The per-slice medians:

| Hero | Report and fight | Median |
| --- | --- | --- |
| Helena | 1p7AXmHfwV9CYMxR fight 30 | 0.371 s |
| Helena | 8vb2pTAhFQRcktaD fight 2 | 0.100 s |
| Meiko | 2NwV9b6jdhFnzXJk fight 2 | 0.401 s |
| Meiko | 3M2vWr8taxVfTQFY fight 53 | 0.137 s |
| Xavian | 1cAfr4DvZKzMqV76 fight 10 | 0.417 s |
| Xavian | 3ZFzwxmn4JaYqR12 fight 1 | 0.232 s |

## Decision

- `ExternalHealing.DefaultInterval` is 0.171 s, the interval of a profile with no `external_healing_interval` line.
- `ExternalHealing.Died` is raised at a death of the rule with the hero's health already full again, and before the
  killing hit's `PartyMember.DamageTaken` event.

## Code

- `src/FellowshipSim.Core/Engine/ExternalHealing.cs`: `ExternalHealing.DefaultInterval`, `ExternalHealing.Died`,
  `ExternalHealing.Death`
