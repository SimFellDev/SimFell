# 0042. Ability hits: crit reads, targeted offensive casts and allocation-free hits

Status: Accepted

## Context

Some crit chance on a hit depends on the hero's state when the hit is released and again when it lands, such as a buff the
next hit to deal damage uses up (Frostweaver's Wrath). Talents and gear that read a "targeted, offensive ability" (Hunter's
Focus, Ruby Storm) mean a hero or weapon ability cast on an enemy the player selects. Ground casts (Fire Ball), abilities
with no target (Detonate, Ice Blitz), Control, interrupts, taunts, movement abilities, auto-attacks and casts that are not
the player's (procs, damage over time, summons) are outside it. In a replay every cast of Twilight Skybolt names target -1,
and its hit strikes the log's enemy. Hits are frequent, so a hit allocates nothing: a `foreach` over a list interface
allocates its enumerator. A sim's report counts crits by each hit's crit chance, because the chance is steadier than the
crits rolled. Thunder Call: Hammer Storm is a hit under another name, dealt by Hammer Storm.

## Decision

- `Ability.HitCritChanceBonuses` are crit chances a hit reads from the hero's state with its other numbers, both as it is
  released and as it lands (`Ability.NumbersNow`).
- `Ability.TargetedOffensive` marks a targeted, offensive ability as defined above. Each such ability sets it in its
  constructor.
- `Ability.StruckEnemy` is the enemy the latest cast of a `TargetedOffensive` ability struck when its hit picks its enemy
  (Twilight Skybolt). It is null for an ability whose hit takes the cast's target and for a cast that struck no enemy.
- `Ability.DealAoeDamage` loops over the target list by index.
- `DamageContext` goes to handlers by `in` (`DamageDealtHandler`).
- `DamageContext.CritChance` is the hit's chance to crit: 0 when it cannot crit, -1 when unknown.
- `DamageContext.AbilityGroup` is the `TallyName` of the ability that dealt the hit (`Ability.DealDamage`), null for a hit of no
  ability. A hit under another name belongs to that ability's group.

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.HitCritChanceBonuses`, `Ability.NumbersNow`,
  `Ability.TargetedOffensive`, `Ability.StruckEnemy`, `Ability.DealAoeDamage`
- `src/FellowshipSim.Core/Domain/DamageContext.cs`: `DamageContext`, `DamageContext.CritChance`,
  `DamageContext.AbilityGroup`, `DamageDealtHandler`
