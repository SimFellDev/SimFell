# 0017. FightRecorder's event handling for speed, cast order and Spirit Points

Status: Accepted

## Context

One ability's hits come in runs. A tuple dictionary key runs slowly in the browser build's interpreter. A Spirit ability
takes its Spirit Points from the pool with no event of its own. An aura reapplied with other values is a new `Aura`
instance of the same key.

## Decision

- `FightRecorder._lastSource` keeps the last damage source by its `DamageContext.AbilityTallyName`, and
  `FightRecorder.Active` finds an active aura by the `Aura` instance itself. Both are speed measures.
- `FightRecorder.KeysOf` finds each watched container's aura keys by the `AuraId` alone, because a tuple key runs slowly
  in the browser build's interpreter.
- `FightRecorder._castStarts` holds the start time of each cast still going. A cast enters the cast list at its start
  time once it completes. A cast with a cast time is therefore ordered before anything used as it finished (an off-GCD
  ability, a channel beginning).
- The `Hero.OnCastCompleted` handler compares the Spirit Points amount after each cast with the last amount, because a
  Spirit ability takes its Spirit Points from the pool with no event of its own.
- `FightRecorder.SpiritChanged`: each second starting before the change keeps the amount before the change, and a second
  starting at the moment of the change has the new amount.
- `FightRecorder._primary` is the fight's main target. Its damage is also summed on its own (`Tally.PrimaryDamage`). The
  field is null for a dungeon.
- `FightRecorder.Active`: the existing `AuraState` carries over to an aura reapplied with other values.

## Code

- `src/FellowshipSim.Core/Engine/FightRecorder.cs`: `FightRecorder._lastSource`, `Active`, `KeysOf`, `_castStarts`,
  `SpiritChanged`, `_primary`, `Tally.PrimaryDamage`, the constructor's `OnCastCompleted` handler
