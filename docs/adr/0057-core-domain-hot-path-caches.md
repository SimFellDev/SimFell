# 0057. Hits, stats and resources read from caches kept equal to a new computation

Status: Accepted

## Context

Every landed hit raises `Hero.TriggerDamageDealt` and reads the hero's derived stats. Action lists read resources at
every decision. These reads dominate a sim's time, and their inputs change far less often than they are read.

## Decision

- `Hero.OnDamageDealt` handlers run in the order they subscribed, together with the handlers of `OnDamageDealtBy` and
  each ability's `Ability.Hit`.
- `Hero` keeps a subscriber table per damage ID (`_damageDealtById`), in subscription order, so a hit reaches only the
  handlers it concerns. Ahead of the dictionary, `_recentDamageIds` and `_recentSubscribers` hold the tables of 64 recent
  damage IDs, one per low bits of the ID. A new subscriber clears every table.
- A `DamageDealtSubscriber` is a handler of every hit, a handler of one damage ID, or an ability's `Ability.Hit`. An
  ability's damage ID is read when the table of an ID is built, after the ability's constructor.
- `Hero.DamageDealtSubscribers` is a method of its own, so `TriggerDamageDealt` allocates the lambda closure only for a
  damage ID new to the hero. A closure's captures are allocated where their scope begins.
- `Hero` keeps each derived stat (Main Stat, crit chance, haste, Expertise, Spirit) in a `DerivedStat` until an aura with
  a modifier of one of its two stats changes or the stat block changes. A hit then reads them without folding auras or
  applying diminishing returns again. The kept value equals the value a new computation gives.
- `ResourceDef.AplName` is set at the record's construction from its `Name`, so equal names give equal fields.
- `ResourcePool` finds a resource by reference in `_byReference` before the dictionary. A hero has a few resources,
  callers pass the declared `ResourceDef`, and the dictionary hashes and compares a record's fields. `_byReference` is
  rebuilt on every change to the dictionary.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.OnDamageDealt`, `Hero.DamageDealtSubscriber`, `Hero.TriggerDamageDealt`,
  `Hero.DamageDealtSubscribers`, `Hero.IsCurrent`, `Hero.DerivedStat`
- `src/FellowshipSim.Core/Domain/ResourceDef.cs`: `ResourceDef.AplName`
- `src/FellowshipSim.Core/Domain/ResourcePool.cs`: `ResourcePool.TryGet`, `ResourcePool.Set`
