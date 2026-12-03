# 0089. Emerald Judgement and Sapphire Aurastone deal their own damage effects

Status: Accepted

## Context

Emerald Judgement is aspect 34 and ability 167. Damage has a chance (the rank's PPM) to conjure an Emerald Spike for Main
Stat damage (effect 93). The spike also triggers the Emerald gem's First Strike. Combat logs: First Strike refreshes with
the spike's hit.

Sapphire Aurastone is aspect 32. The stone lasts as long as the Spirit of Heroism effect from the Spirit Ability is active
on the hero. A percentage by rank of all damage the hero deals accumulates in it. The stone releases it in a pulse of
damage, split evenly between nearby enemies on a fixed period. Damage effect 2347 never crits. Combat logs,
n7zxK8harZT2wjDB fight 9: Spirit of Heroism at 16.604 s and 92.447 s, first pulses at 22.615 s and 98.455 s.

## Decision

- `EmeraldJudgement.Bind` rolls `RealPpm` at each hit of the hero's and erupts the spike under the hit's enemy. The spike
  applies `Emerald.FirstStrike` in its `onLanded` callback, when it deals damage.
- `EmeraldJudgement.Bind`'s `OnDamageDealt` handler captures nothing per hit, and the spike's closures exist only from
  its eruption. This keeps the per-hit handler fast.
- `SapphireAurastone.Bind` stores the rank's share of each hit while Spirit of Heroism runs. Each pulse deals the stored
  amount with a crit chance of 0 and a multiplier of 1.0.
- `SapphireAurastone.FirstPulseSeconds` (6.0) is the first pulse's time after the stone appears. Later pulses come every
  `PulseSeconds` (3.0).

## Code

- `src/FellowshipSim.Core/Customization/Aspects/EmeraldJudgement.cs`: `EmeraldJudgement.Bind`
- `src/FellowshipSim.Core/Customization/Aspects/SapphireAurastone.cs`: `SapphireAurastone.Bind`,
  `SapphireAurastone.FirstPulseSeconds`, `SapphireAurastone.PulseSeconds`
