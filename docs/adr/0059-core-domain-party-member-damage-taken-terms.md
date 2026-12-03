# 0059. A party member's damage-taken terms are measured ratios by hero

Status: Accepted

## Context

A sim of a hero with role healer has every member take the enemies' hits. The terms of each member come from the 41
whole-fight files of patch 0.5.1.0 with a healer, with the healer as the simulated player (`PartyTermMeasureTests`,
data/research/tank-healer/pattern-model/party-terms.txt).

A member's enemy hits have levels. Level 2 is the health lost plus `absorbed`: 0 health lost with an absorb pool left
after the hit, else max(`amount` − `absorbed`, 0) (data/research/tank-healer/absorb-driver/answer.md). Level 3 is
level 2 less the heals and absorbs on the player of every player but the healer: its own, the tank's and the other DPS
players'.

The measurement counts landed enemy hits on the player outside the auras the sim's healer, tank member and party buffs
put on a member (FellowshipSim.Engine's `MemberDamageTakenAuras`).

The game data's `EffectCalculationPresets` rows with `EffectCalculationFlags.Dodge` are `EnemyPhysicalAutoAttack`,
`HeroPhysicalAutoAttack` and `HeroPhysicalAutoAttack_NoCrit`, the auto attack rows.

## Decision

- A tank member's terms are `DamageTakenShares`, one share per `DamageTakenClass`. The member takes each hit as its raw
  amount times the share of the hit's class (`SimulationContext.DealDamageTo`). Each share is the tank's net damage over
  the hits' unmitigated amount (`TankMemberShares`). The tank's own mitigation and self-healing are therefore in it.
- `DamageTakenShares.ClassOf` gives a magic hit `DamageTakenClass.Magic`, a physical hit with `EffectCalculationFlags.Dodge`
  `DamageTakenClass.PhysicalAutoAttack`, and any other hit `DamageTakenClass.Physical`. The Dodge flag marks the auto
  attack rows.
- A DPS member's terms are in `DpsMemberDamageTaken`, by the member's hero. Mitigation is level 2 over the damage-taken
  formula's amount: the `unmitigatedAmount` times `ArmorMultiplier` of the player's `combatantinfo` Armor for a hit whose
  preset has the Armor flag. The sim rolls the member's miss, dodge and parry itself. Sustain is level 3 over level 2 of
  every hit.
- `DpsMemberDamageTaken.For` and `DpsMemberDamageTaken.SustainFor` give 1 for a hero with no measured value.

Each DPS hero's measured values:

| Hero | Mitigation | Measured as | Players | Sustain | Measured as | Per file median | Per file range |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Ardeos | 0.7220 | 17.12 M over 23.70 M | 15 | 0.8424 | 24.13 M over 28.64 M | 0.833 | 0.692 to 0.891 |
| Elarion | 0.6069 | 13.70 M over 22.57 M | 19 | 0.8835 | 28.32 M over 32.06 M | 0.888 | 0.742 to 0.945 |
| Gunde | 0.7143 | 7.77 M over 10.87 M | 7 | 0.8769 | 11.74 M over 13.39 M | 0.887 | 0.813 to 0.932 |
| Mara | 0.6225 | 15.56 M over 25.00 M | 16 | 0.8608 | 25.31 M over 29.40 M | 0.856 | 0.770 to 0.908 |
| Rime | 0.6034 | 11.77 M over 19.51 M | 14 | 0.8470 | 21.70 M over 25.62 M | 0.852 | 0.783 to 0.873 |
| Tariq | 0.5433 | 7.79 M over 14.33 M | 11 | 0.8923 | 17.05 M over 19.11 M | 0.916 | 0.765 to 0.958 |

## Code

- `src/FellowshipSim.Core/Domain/DamageTakenShares.cs`: `DamageTakenShares`, `DamageTakenShares.Of`, `DamageTakenShares.ClassOf`
- `src/FellowshipSim.Core/Domain/DpsMemberDamageTaken.cs`: `DpsMemberDamageTaken` constants, `DpsMemberDamageTaken.For`, `DpsMemberDamageTaken.SustainFor`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.DealDamageTo`
