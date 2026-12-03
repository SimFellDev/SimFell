# 0157. A replay follows the log for gem effects, Anomalous Residue and inhibited auras

Status: Accepted

## Context

- Each Anomalous Residue stack adds `AnomalousResidue.PowerPerStack` to one colour's gem power for a limited duration
  and number of stacks (effects 2704-2710, base effect 2709).
- The gem heal and absorb handlers stay off when `Hero.FollowsLog` is set.
- The game switches some effects off while another effect is on. The first effect keeps its stack count, and the log
  shows the switch as `removebuff` and `applybuff`. A spend under Deadly Scheme: Active logs `refreshbuff` with no number
  when the count falls and `applybuffstack` when it rises. The `applybuff` at the end has no number when a spend came
  during Active. Effect 2068 has the switching tag. T2qLPpmMkrAtJ9B1 fight 18 at 35.812 to 38.916: stacks off, a
  number-less refresh, a lower count, a number-less apply, a higher count.
- Measured on the 23 Mara fights of data/fights, the switch and the other effect's event are within a millisecond at
  nearly every Deadly Scheme switch (T2qLPpmMkrAtJ9B1 fight 18, CwmX2Tb8GA6hyc1v fight 8).

## Decision

- A replay follows the log's Anomalous Residue stacks on the player and changes the gem power with them through
  `AnomalousOrbs.SetResidue`.
- `FollowedGemEffects` lists log IDs (effect IDs + 1,000,000) of the heals of Reaper's Reprieve, Unyielding Vitality,
  Rogue's Resurgence and Gilded Broach and the absorbs of Sentinel's Bastion, each gem at both ranks. A replay takes these
  from the log.
- `InhibitedAuras` reads the log's events of an effect switched off while another effect is on.
- `InhibitedAuras.SwitchSeconds` is 0.002 s between the effect's switch and the other effect's event, in either order.

## Code

- `src/FellowshipSim.Engine/Replay/AnomalousResidue.cs`: `AnomalousResidue`, `AnomalousResidue.PowerPerStack`
- `src/FellowshipSim.Engine/Replay/FollowedGemEffects.cs`: `FollowedGemEffects`
- `src/FellowshipSim.Engine/Replay/InhibitedAuras.cs`: `InhibitedAuras`, `InhibitedAuras.SwitchSeconds`
