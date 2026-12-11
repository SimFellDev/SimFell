# 0101. Passive and health-triggered protective enchants

Status: Accepted

## Context

- A character has at most 3 protective enchants at once. The source is the user, not game data.
- The Beetle is protective enchant 52 (codex record, build 26320967): a single hit above 40% of max health is reduced by 25%,
  once every 20 seconds. The comparison is strict (`GA_Trait_BigBlowMitigation_Monitor` offset 751, build 27271866).
- The Lake is protective enchant 56: 20% reduced Area of Effect damage. Its effect 2853 is infinite with the modifier
  Avoidance Additive 0.2 (codex records, build 26320967). The damage-taken formula applies Avoidance to a hit with the
  Avoidance flag. Combat logs: Arcane Volley's direct hits (ability 749, preset EnemyMagicalArea) on the Vigour, Sylvie and
  Aeona slices with The Lake, 93 hits, have a median of 1.000 of the log with the 0.2 (Vigour Prvc4XmbdHBaVRKy fight 12 and
  VTghN4MvYn73PW9k fight 1 among them). The log's direct hit over its DoT tick is 0.800 with The Lake and 1.000 without
  (`DamageTakenPresetLogTests`; data/research/tank-healer/volley-rows/answer.md).
- The Mountain is protective enchant 53 (codex record, build 26320967): when damage would kill the hero, health is set to 1
  and the hero is Immune for 3 seconds, once every 480 seconds. Its granted ability 1950 applies effect 2712, Ancestral
  Intervention: DamageMitigationScale Override 0 for 3 seconds (codex record, build 27271866). The cooldown is UNVERIFIED.
- The Oak is protective enchant 62: Armor increased by 25%. Its effect 2852 is infinite with the modifier Armor
  Multiplicitive 1.25 (codex records, build 26320967). A combatantinfo's armor is (gear Armor + Stoic's Teachings) x 1.25 for
  every player with The Oak, and has no factor for the others (56 whole-fight files: 209 of 224 players exactly, the rest
  with a further Armor term of their own). Exact replay hits with the Armor flag on Meiko with The Oak read the log's at engine
  Armor / 1.25 at 0, 1, 2 and 3 stones (2NwV9b6jdhFnzXJk fight 2, 7Zmfx9gq6HjvThzc fight 2, BWFTRPJkz24QLjxM fight 2).
  Without The Oak they read the log's at the engine's Armor (DYL3Ph6Fkgp8jVbw fight 1, fXyzwGcQkTrLD34R fight 4).
- The Gryphon is protective enchant 54: Magic Damage Reduction increased by 10%. Its effect 2851 is infinite with the modifier
  MagicDamageReduction Additive 0.1 (codex records, build 26320967). UNVERIFIED: no log has confirmed the value (WP14 and
  WP15's measures).

## Decision

- `ProtectiveEnchant.MaxPerBuild` is 3.
- `TheBeetle.Bind` handles `PartyMember.HitReductions`. The hit's size is the amount reaching the hero's health, after the
  absorbs. Each fight's cooldown starts ready.
- `TheLake.Bind`, `TheOak.Bind` and `TheGryphon.Bind` add their aura to `Hero.PassiveAuras`.
- `TheMountain.Immunity` is a `StatType.DamageMitigationScale` of 0. `PartyMember.BeforeDeath` keeps the hero at 1 health.
  Each fight's cooldown starts ready.
- `TheOak.BaseArmor` is the build's Armor / 1.25 with The Oak among its augmentations. The aura's 1.25 adds to the other
  Multiplicitive Armor modifiers.

## Code

- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/ProtectiveEnchant.cs`: `ProtectiveEnchant.MaxPerBuild`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheBeetle.cs`: `TheBeetle.Bind`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheLake.cs`: `TheLake.Buff`, `TheLake.Bind`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheMountain.cs`: `TheMountain.Immunity`, `TheMountain.Bind`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheOak.cs`: `TheOak.Buff`, `TheOak.BaseArmor`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheGryphon.cs`: `TheGryphon.Buff`
