# 0065. A tank member takes each hit as measured shares of the hit's class and a sustain share

Status: Accepted

## Context

`TankMemberShares` holds each tank hero's `DamageTakenShares` and sustain share, measured over the 41 whole-fight files
of patch 0.5.1.0 with a healer, the healer as the simulated player (`PartyTermMeasureTests`,
data/research/tank-healer/pattern-model/party-terms.txt).

- A share is the tank player's level 2 over level 1 by the `DamageTakenClass` of each hit, over hits outside the auras the
  sim's healer and party buffs put on a member (FellowshipSim.Engine's `MemberDamageTakenAuras`).
- Level 1 is the hit's `unmitigatedAmount`. A miss, dodge or parry has none. It counts the mean of its ability's landed
  hits on the tank in its file, as the pattern reader counts it, and 0 in level 2, so the share holds the tank's
  avoidance.
- Level 2 is health lost plus `absorbed`: 0 health lost with an absorb pool left after the hit, else
  max(`amount` - `absorbed`, 0) (data/research/tank-healer/absorb-driver/answer.md).
- The sustain share is level 3 over level 2 of every hit. Level 3 is level 2 less the heals and absorbs on the tank from
  every player but the healer, the tank's own included. Per file it varies less than the same heals and absorbs per
  second, so the sim takes it as a share of each hit.
- A hit's class is its creature ability's preset (`DamageTakenShares.ClassOf`). An ability of no creature takes the
  pattern reader's log rule.

| Hero | Players | Level 1 outside the auras, by class | Sustain | Sustain per file: median, range, coefficient of variation (per second) |
| --- | --- | --- | --- | --- |
| Helena | 16 | 512.9 M, 72.0 M, 31.9 M | 84.71 M over 135.65 M | 0.626, 0.524 to 0.703, 0.099 (0.346) |
| Meiko | 19 | 361.4 M, 45.8 M, 38.6 M | 82.02 M over 107.77 M | 0.771, 0.457 to 0.888, 0.155 (0.322) |
| Xavian | 6 | 230.0 M, 37.6 M, 22.1 M | 20.50 M over 47.91 M | 0.437, 0.297 to 0.548, 0.213 (0.261) |

## Decision

- `TankMemberShares.Helena`, `Meiko` and `Xavian` are the measured class shares, and `HelenaSustain`, `MeikoSustain` and
  `XavianSustain` the measured sustain shares.
- `PartyMember.TankShares` holds the shares for a member other than the hero with role `Role.Tank` and
  `PartyMemberSpec.DamageTaken`. It is null for the hero and every other member, which take each hit through the
  damage-taken formula.

## Code

- `src/FellowshipSim.Core/Domain/TankMemberShares.cs`: `TankMemberShares`
- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.TankShares`
