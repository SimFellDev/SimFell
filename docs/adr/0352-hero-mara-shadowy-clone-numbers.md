# 0352. Matriarch Macabre's shadowy clones keep Mara's numbers from before the cast's own hit

Status: Accepted

## Context

- Both clones of a Queen's Fang or an Arachnid Assault keep Mara's numbers at the cast (Mara `NOTES.md`, Shadowy clones).
- A hit's procs change Mara's numbers. The clones' numbers are those before the cast's own hits and their procs.
- Combat logs (3 fights): the shadowy clones' Queen's Fangs deal a share of what the cast's bonuses give them for the Feed the
  Queen bonus, and the clones have every other bonus.
- Assassin's Guile's damage multiplier is one the clones keep.
- In the combat log a shadowy clone's hits have the copied ability's own log ID, so the name alone separates the clone's
  damage from Mara's.
- In the log each clone of an Arachnid Assault strikes the cast's enemies in an order of its own.

## Decision

- `MatriarchMacabre.CloneHitName` appends " (shadowy clone)" to the ability's name, and a clone's hits keep the
  ability's log ID.
- `QueensFang.Strike` and `ArachnidAssault.Strike` call `Mara.Matriarch.KeepCast` before the cast's own hits. `KeepCast` reads
  `NumbersNow` with no enemy at `MatriarchMacabre.ClonePower` of the cast's power, and whether Maiden of Death is active.
- `MatriarchMacabre.StrikeNumbers` takes the kept numbers and reads the enemy's multipliers and crit chance at the strike,
  correcting Maiden of Death's target multiplier when its state changed since the cast.
- `QueensFang.OwnHitMultipliers` apply to the cast's own hit alone and are read and used up as the cast strikes. Feed the Queen
  adds its bonus there (`FeedTheQueen.Bind`), so the clones have none of it.
- `AssassinsGuile.Bind` multiplies `cast.DamageMultiplier` in `Hero.OnCastResolving`, so the clones keep it through
  `CastDamageMultiplier`.
- `ArachnidAssault.Strike` schedules each clone's hit on an enemy through `IOutcomeSource.ChooseTarget` with that enemy
  preferred, so a replay strikes the log's next enemy.

## Code

- `src/FellowshipSim.Core/Heroes/Mara/Abilities/MatriarchMacabre.cs`: `MatriarchMacabre.CloneHitName`, `MatriarchMacabre.KeepCast`, `MatriarchMacabre.StrikeNumbers`,
  `MatriarchMacabre.Imitate`
- `src/FellowshipSim.Core/Heroes/Mara/Abilities/QueensFang.cs`: `QueensFang.OwnHitMultipliers`, `QueensFang.Strike`
- `src/FellowshipSim.Core/Heroes/Mara/Abilities/ArachnidAssault.cs`: `ArachnidAssault.Strike`
- `src/FellowshipSim.Core/Heroes/Mara/Talents/FeedTheQueen.cs`: `FeedTheQueen.Bind`
- `src/FellowshipSim.Core/Heroes/Mara/Talents/AssassinsGuile.cs`: `AssassinsGuile.Bind`
