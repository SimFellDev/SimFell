# 0373. Talent effects that apply once per cast

Status: Accepted

## Context

- Square Hammer's Expertise (effect 3159) comes as a Skull Crusher or Hammer Storm consumes the stacks.
- Them Bones rolls once per Skull Crusher cast. Combat logs (3 Tariq fights): grievous Skull Crusher hits come with the
  thunder bolt as well as the physical hit.
- Mouth for War gives one Focused Wrath stack per Leap Smash cast that hits an enemy.

## Decision

- `SquareHammer` consumes the stacks in `Hero.OnCastResolving`, as the spender resolves, so the spender's own hits
  have the Expertise of `SquareHammer.Active`.
- `ThemBones` rolls in `Hero.OnCastResolving` and adds its crit chance to the cast's `CritChance`, so every hit of the
  cast has it.
- `MouthForWar` applies `FocusedWrath.Buff` on `LeapSmash.Smashed` when the list of enemies hit is not empty.

## Code

- `src/FellowshipSim.Core/Heroes/Tariq/Talents/SquareHammer.cs`: `SquareHammer.Bind`
- `src/FellowshipSim.Core/Heroes/Tariq/Talents/ThemBones.cs`: `ThemBones.Bind`
- `src/FellowshipSim.Core/Heroes/Tariq/Talents/MouthForWar.cs`: `MouthForWar.Bind`
