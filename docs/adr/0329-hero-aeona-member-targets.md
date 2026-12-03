# 0329. Aeona's member targets and member hits in a sim and a replay

Status: Accepted

## Context

- Amend Fate (ability 1964) cleanses up to 787.5% of Intellect of the target's Stagger stored in Aura of Deferred Fate,
  heals the target for 200% of the amount cleansed and generates Mana from it. Its cost is 30 Chrona =
  Round(MaxResources × `Constants.ResourceCostInPercentage`) (game data `GMMC_Lisa_ResourceManager` on effect 2741). The heal
  is effect 2740 under the ability's ID. The combat log's cast names no target.
- Temporal Barrage (ability 1926) is a 2 s channel ticking every 0.5 s (hasted), with a bolt at the channel's start and at
  each of its 4 ticks. Its 15 s cooldown is shortened by Haste as it starts (game data `cooldownDurationScalesOff` has
  Haste), and it costs 49 Mana. Each bolt deals 191% of Intellect magic damage to an enemy or 522% of Intellect healing to an
  ally, generates 4 Chrona (6 on crit), and can be cast while moving.
- A replay deals the members other than Aeona no hit, so their hits put nothing into Aura of Deferred Fate (1002739). The
  log has each staggered part as an `absorbed` event of 1002739.
- Epoch Break holds each member's health for 6 s, and the member loses the held health at the end.

## Decision

- `AmendFate.Execute` cleanses the member the cast names, the hero when none. In a replay it takes the member of the
  cast's heal (`IOutcomeSource.SelectMembers`).
- `TemporalBarrage.OnChannelTick` heals on a cast on a member (`Hero.CastMember`) or with no enemy. In a replay the healed
  member is the log's; in a sim it is the cast's member or the member with the least health share.
- `Aeona.TakeLoggedMemberAbsorbed` adds each logged part of 1002739 on another member to that member's Stagger in a replay.
  Aeona's own hits stagger in the engine.
- `EpochBreak.Bind` adds a `PartyMember.HitReductions` handler for each member. While Epoch Break holds a paused member's
  health, the handler stores the health amount of each hit after its Stagger in `_held`, and `EpochBreak.Release` takes it
  off the member's health before the release heal.

## Code

- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/AmendFate.cs`: `AmendFate.Execute`
- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/TemporalBarrage.cs`: `TemporalBarrage.OnChannelTick`,
  `TemporalBarrage.HealedMember`
- `src/FellowshipSim.Core/Heroes/Aeona/Aeona.cs`: `Aeona.TakeLoggedMemberAbsorbed`
- `src/FellowshipSim.Core/Heroes/Aeona/Abilities/EpochBreak.cs`: `EpochBreak.Bind`, `EpochBreak.Release`
