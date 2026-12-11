# 0172. A replay applies other players' logged auras through PartyBuffs and compares the hero's own through ModeledAuras

Status: Accepted

## Context

Passive auras are up all fight in the engine, and logs do not report them as buffs.

Some buffs never appear in the log and follow another effect's presence. A sigil buff's value depends on the giver's
sigil rank: gear ranks plus weapon-tree points.

Healer heroes' auras on another member that change damage taken:

- Sylvie: Ironleaf Ward (effect 1484, `IncomingDamageMultiplier` MultiplyCompound 0.8), Dryad's Haven's reduction (effect
  2468, `PhysicalDamageReduction` and `MagicDamageReduction` Additive 0.1) and Bluey's Gambit on the protected ally
  (effect 1422, `IncomingDamageMultiplier` MultiplyCompound 0.95). Effect 1422 has `EffectLogic.System` and no log event.
  Fluttercall: Protect (effect 1485) applies it to its target when its Sylvie has the talent (export effect 1422 linkedBy
  1485, talent 26; `BlueysGambitLogTests`).
- Sylvie's Natural Selection on each member: effect 2731 of ability 1956, Stamina Multiplicitive 1.25 with
  `EffectLogic.RemoveOnSourceDeath` (export effect 2731). The log removes it from every member at the Sylvie's death and
  applies it again at her return. The member's `maxHitPoints` is 0.81 of its value meanwhile (`NaturalSelectionLogTests`).
- Vigour, each `IncomingDamageMultiplier` MultiplyCompound: Lightshaper's Ward (effect 1342, 0.8, ability 111's
  `ReducedIncomingDamageScale`), Ceremony of Light (effect 2278, 0.9, talent 393's `DamageReduction.ReductionMultiplier`)
  and Residual Luminosity (effect 2838, 0.95, ability 996's tooltip). The log has the part of each hit Meticulous
  Runesmith's shield (1002289) takes as an absorbed event.
- Aeona: Resonant Fate's reduction (effect 3259), `IncomingDamageMultiplier` MultiplyCompound 0.88 for 15 s (talent 536's
  tuning value `OverhealToDamageReduction.IncomingDamageMultiplier`). The log has the part of each hit Aura of Deferred
  Fate's staggered share (1002739) takes as an absorbed event.
- Helena: Martial Command's share of her Toughness reduction (effect 1240, physical and magic x 0.825 at Toughness level
  4) and Grand Melee's friendly aura (effect 2205, magic x 0.8, tuning `FriendlyAura.IncomingMagicDamageScaler`, allies
  within 15 m). In the logs magic hits on another player under 1002205 have a median engine over log ratio of 1.25 alone
  (Vigour, 28 hits) and 1.43 to 1.52 with Martial Command.

## Decision

- `ModeledAuras.Defs` has the hero's declared and runtime auras with a log ID, leaving out `Hero.PassiveAuras`. An aura the hero
  registered (`Hero.Register`) comes before a declared aura of the same log ID, so an aura the replay syncs to the log has
  its rank's modifiers. `TheWayfarer.Bind` registers its ranked buff.
- `PartyBuffs.All` lists the buffs other players put on the replayed player and the auras on enemies that change damage
  taken. A logged aura from another actor is applied with its listed effect, one instance per giver, and the log decides
  when it ends. A logged buff on the player with no entry is reported as unmodeled in the review; an entry goes into
  `PartyBuffs.All` when it matters.
- A sigil buff's `PartyBuffs.PartyBuff.ValueByGiverRank` has the modifier value at each sigil rank, and the giver's rank
  picks the value.
- `PartyBuffs.PartyBuff.LoggedAs` is the log ID of the effect whose presence a buff follows, for a buff the log never
  shows. With `PartyBuffs.PartyBuff.GiverTalentId` a giver with that talent alone has it. Bluey's Gambit follows the log's
  1001485 from a Sylvie with talent 26.
- `PartyBuffs.NaturalSelectionStamina` is 1.25.
- `PartyBuffs.All` has an entry for each healer aura above. Meticulous Runesmith's shield and Aura of Deferred Fate's
  staggered share have no entry; the replay takes their absorbed events with the other casters' absorbs.

## Code

- `src/FellowshipSim.Engine/Replay/ModeledAuras.cs`: `ModeledAuras.Defs`
- `src/FellowshipSim.Engine/Replay/PartyBuffs.cs`: `PartyBuffs`, `PartyBuffs.PartyBuff`,
  `PartyBuffs.PartyBuff.ValueByGiverRank`, `PartyBuffs.PartyBuff.LoggedAs`, `PartyBuffs.PartyBuff.GiverTalentId`,
  `PartyBuffs.NaturalSelectionStamina`, `PartyBuffs.All`
