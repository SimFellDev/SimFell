# 0121. Voidbringer's Touch erupts at the Main Stat cap with all the owner's crit chance and no Expertise

Status: Accepted

## Context

- Voidbringer's Touch is weapon ability 155 (weapon power 349, debuff effect 68). It stores a share of all damage the
  owner deals to any enemy and erupts as a shadowy explosion on expiry or at the Main Stat damage cap. It always
  triggers when the stored damage exceeds the enemy's remaining health.
- The user stated: hitting the cap erupts at once, and the eruption's crit chance is the owner's plus the bonus, with the
  overflow a grievous crit.
- Combat logs n7zxK8harZT2wjDB fight 9: the four eruptions that match in time match the log's damage closely. With
  Expertise they were too high.
- UNVERIFIED: two of six eruptions in n7zxK8harZT2wjDB fight 9 come earlier in the log than the engine's cap allows.

## Decision

- Each hit of the owner adds `Constants.AccumulativeDamageFactor` of its damage to the store. The store erupts at the
  cap, `Constants.MaxDamageCoefficient` x Main Stat with Main Stat buffs such as Martial Initiative, or when it holds
  more than the enemy's remaining health.
- `VoidbringersTouch.Erupt` deals the cap's damage scaled by damage buffs (Winter's Embrace, Ice Blitz) and weapon
  bonuses, without Expertise. Short of the cap it deals the stored share of it.
- `VoidbringersTouch.CritChance` is 1.0, added to all of the owner's crit chance. The overflow over 100% is a grievous
  crit.

## Code

- `src/FellowshipSim.Core/Customization/WeaponAbilities/VoidbringersTouch.cs`: `VoidbringersTouch.CritChance`,
  `VoidbringersTouch.Cap`, `VoidbringersTouch.Erupt`, `VoidbringersTouch.Execute`
