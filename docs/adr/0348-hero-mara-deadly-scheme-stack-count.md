# 0348. Deadly Scheme keeps its own Energy count, and the buff shows it

Status: Accepted

## Context

- Talent 110: "For every few Energy you spend you gain a stack of Deadly Scheme (effect 2434). At full stacks it activates
  (effect 2068), causing your next Queen's Fang or Arachnid Assault to have increased Critical Strike chance."
- Combat logs (Fc8v6yWxD14GQMnV fight 19): the stacks past `DeadlyScheme.Constants.MaxStack` carry over. While Active is on, the
  stacks keep counting without the buff, and they come back as the finisher uses Active up (@ 25.692).
- Effect 2434 is off while Active is on (its ongoing tag requirements ignore
  `CustomGrantedTags.Mara.Talent.ResourceAttackSpenderCritChance.Proc`) and keeps its stack count: the count a spend set, or
  `DeadlyScheme.Constants.MaxStack` with no spend during Active. The talent's ability sets the stack count, and no node runs as
  Active runs out (T2qLPpmMkrAtJ9B1 fight 18 @ 544.776: the buff is back at full stacks, and the next spend shows the count).
- Combat logs (Fc8v6yWxD14GQMnV fight 19 @ 473.015): Mara's death removes the buffs, and the count starts again after she is
  back. Active running out keeps the count.
- Combat logs (GXFz3pZ94aQr2chV fight 3 @ 1.036): the first spend shows the stacks held from before the fight plus the spend's.

## Decision

- `DeadlyScheme` counts the Energy spent in `_energy`. `DeadlyScheme.Show` sets effect 2434's stacks from it, and at
  `Constants.MaxStack` takes `MaxStack` x `ResourcePerStack` off the count and applies Active.
- A spend during Active adds to the count and sets `_spentWhileActive`, with no change to the buffs.
- As Active runs out, `DeadlyScheme.HeldStacks` puts effect 2434 back: `Constants.MaxStack` with no spend during Active,
  otherwise the count.
- A removal of effect 2434, or of Active before its expiry, from outside the talent resets the count. `_changing` marks the
  talent's own changes, so they leave the count alone.
- Stacks of effect 2434 given from outside set the count: `_energy` becomes the stacks x `Constants.ResourcePerStack` plus the
  remainder under one stack.

## Code

- `src/FellowshipSim.Core/Heroes/Mara/Talents/DeadlyScheme.cs`: `DeadlyScheme.Bind`, `DeadlyScheme.Show`,
  `DeadlyScheme.HeldStacks`
