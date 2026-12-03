# 0063. A sim holds situational auras by rule and a replay takes them from the log

Status: Accepted

## Context

Some auras depend on state the engine has no model of: the hero's own health, standing still, fighting a boss, or where
each party member stands. The log has the events of these auras.

## Decision

- `Hero.SituationalAuras` holds these auras. A sim keeps them up all fight. Might of the Minotaur is the exception: it
  follows the hero's health through `OnHealthChanged`. A replay applies and removes each when the log does.
- `Hero.LoggedSituationalAuras` holds auras that follow a situational aura in the game and that a sim never applies
  (Patient Soul's 6 s after the hero moves). A replay applies and removes them when the log does.
- `Hero.BossAuras` holds the situational auras up only in combat with a boss (Ruby's Blessing of the Conqueror). A sim
  without a boss (`FightOptions.Boss`) takes them off as each fight starts. A replay follows the log for them.
- `Hero.MemberAuras` holds the hero's auras on party members whose members depend on where each member stands (Sylvie's
  Safe Haven). A sim applies each by its ability's own rule. A replay applies and removes each on each member when the
  log does, the hero's member included.
- `Hero.ApplyMemberAura` puts the aura on the member unless the aura is one of `MemberAuras` and the hero has `FollowsLog`
  set; the log's events then give it. It returns true when it applied the aura.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.SituationalAuras`, `Hero.LoggedSituationalAuras`, `Hero.BossAuras`,
  `Hero.MemberAuras`, `Hero.ApplyMemberAura`
