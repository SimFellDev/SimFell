# 0369. Safe Haven's member auras follow the log, and Natural Protector shields each member once a haven

Status: Accepted

## Context

- Combat logs, the 21 Sylvie slices: 1,135 applications of Safe Haven's buff 1002269 for 233 casts, because members walk
  in and out of the haven.
- Natural Protector is talent 173: Ironleaf Ward and Safe Haven shield for 15 s, up to 1755% intellect, with damage to the
  shield reduced by 50%. It is effect 2240 (`TargetAbsorb.Duration` 18 s, `AbsorbConsumptionScaler` 0.5). The amount is
  17.55 x Intellect x (1 + Expertise), WP05's absorb amount.
- Combat logs, the 26 Sylvie slices of patch 0.5.1.0, 310 Safe Haven casts: each member a haven covers has one 1002240
  (1,188 member-havens; 263 with the member leaving and coming back, 2 to 9 gains of 1002269). 1,023 come at the cast and
  190 later, each in the millisecond of that member's first gain of 1002269 in the haven (3nm4cBv9ACQw7THd fight 7: cast
  28.349, member 76 at 31.623; cast 97.335, member 76 at 97.471).

## Decision

- `Sylvie.MemberAuras` lists Safe Haven's buff and Dryad's Haven's reduction. They apply to the members in the haven, and
  a replay follows the log's members.
- `NaturalProtector.Bind` shields the warded ally of each Ironleaf Ward, and each member at its first gain of
  `SafeHaven.Buff` in a haven.
- `NaturalProtector.Entered` starts the next haven at a gain after `SafeHaven.AbilityDuration`, and returns true at a
  member's first gain in the haven.
- `NaturalProtector.Bind` binds the hero's aura-gain handler once, because the hero outlives each fight. The handler reads
  the fight's `HeroMember` at event time. The other members' handlers are bound at each `FightBegun`.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/Sylvie.cs`: `Sylvie.MemberAuras`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/NaturalProtector.cs`: `NaturalProtector`, `NaturalProtector.Bind`,
  `NaturalProtector.Entered`
