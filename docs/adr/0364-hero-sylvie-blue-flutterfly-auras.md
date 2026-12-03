# 0364. The Blue Flutterfly's auras on Sylvie are internal and start at the pull

Status: Accepted

## Context

- Fluttercall: Protect is ability 1079 and Fluttercall: Embrace is ability 1080. The protected ally gets 100% increased
  healing from Flutterfly Healing. On Sylvie the Blue Flutterfly gives 50% more Flutterfly Healing and 20% reduced Mana
  cost.
- Ability 1079 and 1080 text: "100% increased healing from your Flutterfly Healing effects" on the protected ally.
- Ability 1080 text and effect 1486: "all Flutterfly Healing you do is increased by 50%" while the Blue Flutterfly is on
  Sylvie.
- Effect 1486: "Your abilities have 20% reduced Mana cost" while the Blue Flutterfly is on Sylvie.
- Effect 1486 on Sylvie is infinite, `EffectLogic.System`, logged as 1001486. Combat logs show Fluttercall: Embrace
  (1001486) among her `combatantinfo` auras (xkGbdm8aNDwTcgjF fight 17, p8VJDcBdxa7ghqG3 fight 124). The log has it in
  `combatantinfo` alone. A fight with no event of it (HrNZ6wQfFKGxybDR fight 1, kYCNMwGW6cRKngr2 fight 2,
  v8rhNxVc3PwDqzBA fight 4) reads as absent in the log's aura state.
- Bluey's Gambit is talent 26. Effect 2291 on Sylvie (from Fluttercall: Embrace) and effect 1422 on the protected ally are
  each IncomingDamageMultiplier MultiplyCompound 0.95, from effect 1486's `BonusDamageReduction`.
- Game data (game-data-authority, game-data-binary): `GE_Mosse_BlueButterfly_SelfBuff` (1486, Fluttercall: Embrace) links
  2291 under RequiredSourceTags `Talents.Mosse.BlueFlutterfly.TargetBonus` (`CRLinkedEffectComponent`), tested once as
  1486 becomes a new active effect (0x1450BEF10). A removal of 1486 removes it (0x145030020). The pull's 1486 comes from the
  butterfly passive in PossessedBy, before the TalentComponent grants the talent tag in Restart (OnPossess 0x143DACCF0), so
  it has no 2291. An Embrace cast's 1486 has it.
- Combat logs, 26 Sylvie slices of patch 0.5.1.0: no 1002291 event. With the Blue Flutterfly on Sylvie from the pull and no
  Embrace cast, her hits taken match the log without x0.95 (J7Pxa8tqcnzAThCB fight 7, 107 hits; v8rhNxVc3PwDqzBA fight 4,
  157 hits). After the Embrace cast every hit matches with it (T2qLPpmMkrAtJ9B1 fight 18 from 68.434 s, 345 hits;
  za2QymCwxMcqfH16 fight 20 from 62.815 s, 266 hits).

## Decision

- `FluttercallProtect.ProtectedFlutterflyHealing` is 2.0, `FluttercallProtect.EmbracedFlutterflyHealing` is 1.5 and
  `FluttercallProtect.EmbracedManaCost` is 0.8.
- `FluttercallProtect.Embrace` is an internal aura with no log ID. `FluttercallProtect.BeginFight` applies it at the
  pull. In a replay the Fluttercall: Protect and Fluttercall: Embrace casts move it.
- `BlueysGambit.OnSylvie` is an internal aura with no log ID, so the replay keeps the engine's. `BlueysGambit.Bind`
  applies it on `FluttercallProtect.Recalled` alone: a Fluttercall: Embrace cast gives it and the pull does not.
  `FluttercallProtect.Moved` to an ally removes it and applies `BlueysGambit.OnAlly` (effect 1422) to the ally.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/FluttercallProtect.cs`: `FluttercallProtect`,
  `FluttercallProtect.ProtectedFlutterflyHealing`, `FluttercallProtect.EmbracedFlutterflyHealing`,
  `FluttercallProtect.EmbracedManaCost`, `FluttercallProtect.Embrace`, `FluttercallProtect.BeginFight`
- `src/FellowshipSim.Core/Heroes/Sylvie/Talents/BlueysGambit.cs`: `BlueysGambit`, `BlueysGambit.OnSylvieEffectId`,
  `BlueysGambit.OnSylvie`, `BlueysGambit.Bind`
