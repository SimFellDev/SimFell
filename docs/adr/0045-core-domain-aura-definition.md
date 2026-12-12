# 0045. Aura definition: identity, stacking rules and cached keys

Status: Accepted

## Context

An aura's ID and stat mask are read on every aura lookup and every stat fold. `AuraDef` is a record, so every field joins
its equality. Combat logs remove every aura of a hero at its death, except a few. An action list reacts to a proc only
after the proc reaction time. Hero auras are declared as `public static readonly AuraDef` fields, and the build lists them.

## Decision

- `AuraDef.Id` (an `AuraId`) is set once. The `init` of `Name`, `LogId` and `SourceId` sets it again, so a `with` copy has
  its own ID.
- `AuraDef.SourceId` names who applied the aura. The same aura from different sources stacks as separate instances; 0 means
  one instance.
- `AuraDef.StatMask` is built once. The `init` of `Modifiers` rebuilds it.
- `AuraDef.RefreshCarryoverFraction`: a refresh carries over the time left, up to this fraction of `Duration`. 0 restarts
  the duration.
- `AuraDef.ReapplyExtendsSeconds`: above 0, a re-application adds this many seconds to the time left.
- `AuraDef.ExtendedDurationLimitSeconds`: above 0, the extension stops at this many seconds after the aura's application.
- `AuraDef.ReapplyKeepsExpiry`: a re-application adds its stacks and keeps the time left.
- `AuraDef.KeepsOnDeath`: the aura stays at the hero's death.
- `AuraDef.ExpiryRemovesOneStack`: an expiry takes one stack and restarts the duration. The expiry of the last stack
  removes the aura.
- `Aura.Seen` returns the aura as an action list sees it with the proc reaction time. A proc gained less than the reaction
  time ago is in its state before the gain: its stacks then (no more than now) and its expiry then, or null when it was down
  or that expiry has passed. Any other aura is as it is.
- `AuraDef.AplName` (the `AuraName` of the aura's slug) and `AuraDef.TallyName` are set with `Name`. Each is the one object
  of its name, so equal names give equal fields.
- `AuraDef.DeclaredOn` returns every aura declared as a `public static readonly AuraDef` on the given types or their base
  classes. FellowshipSim.Core.Generators' `DeclaredAurasGenerator` writes the table of declarations at build time.

## Code

- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraDef.Id`, `AuraDef.AplName`, `AuraDef.TallyName`, `AuraDef.SourceId`,
  `AuraDef.StatMask`, `AuraDef.RefreshCarryoverFraction`, `AuraDef.ReapplyExtendsSeconds`,
  `AuraDef.ExtendedDurationLimitSeconds`, `AuraDef.ReapplyKeepsExpiry`, `AuraDef.KeepsOnDeath`,
  `AuraDef.ExpiryRemovesOneStack`, `AuraDef.DeclaredOn`, `Aura.Seen`
- `src/FellowshipSim.Core/Domain/AuraSlots.cs`: `AuraSlots.Of`, `AuraSlots.NameOfAura`
