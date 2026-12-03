# 0302. ReactionTimeTests measures a hero's delay to cast from the end of the last hold

Status: Accepted

## Context

- An exact replay casts at the log's times. At each cast on the global cooldown the engine has the hold of the hero
  before it: the global cooldown, a cast time, a channel or the ability's own cooldown.
- A delay longer than 1 second is the player doing something else (moving, waiting), and no reaction.

## Decision

- `ReactionTimeTests` measures, for the hero `REACTION_HERO` names, the delay from the end of the last hold to the log's
  cast time, over every downloaded fight (data/fights) of the patch the engine models. Without `REACTION_HERO` it does
  nothing.
- `ReactionTimeTests.IdleSeconds` is 1.0. The statistics are over the delays under it, and a longer delay counts as idle.
- The result is saved as data/accuracy/<Hero>/reaction.txt. Run: `REACTION_HERO=Rime dotnet test -c Release --filter
  ReactionTimeTests`.

## Code

- `tests/FellowshipSim.Tests/ReactionTimeTests.cs`: `ReactionTimeTests`, `ReactionTimeTests.IdleSeconds`
