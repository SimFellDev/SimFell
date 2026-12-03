# 0092. Gem power heals and absorbs start late and have no Expertise term

Status: Accepted

## Context

- Each event on the simulation queue is a decision point of the hero's action list. A gem power healing or shielding a hero
  who takes no damage therefore moves the hero's own rolls.
- Combat logs: Sentinel's Bastion - II's `absorb` at its `applybuff` is 0.1500 of the player's `maxHitPoints` in
  Prvc4XmbdHBaVRKy fight 12 (Helena, 6,565 of 43,772) and xkGbdm8aNDwTcgjF fight 2 (Helena). Both players have Expertise
  from their gear.

## Decision

- `GridChain` starts at the first event with the hero's health in play (a hit or a loss), not at the fight's start. It runs
  on the grid of the fight's start: `GridChain.Period` after the start, twice that after it, and so on.
- `GridChain`'s `runsAtWindowStart` is true when the window holding the start has already run at its start. The chain then
  runs at its start with the seconds elapsed in the window. The run callback has the seconds into the window, 0 on the grid's
  time.
- `MaxHealthHeal.Absorb` gives share times max health, with no Expertise term.

## Code

- `src/FellowshipSim.Core/Customization/GridChain.cs`: `GridChain`, `GridChain.Start`
- `src/FellowshipSim.Core/Customization/MaxHealthHeal.cs`: `MaxHealthHeal.Absorb`
