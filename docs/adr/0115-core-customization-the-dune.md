# 0115. The Dune's Grace comes from the log's events

Status: Accepted

## Context

- The Dune is protective enchant 55: the defensive ability further reduces Magic Damage taken while active. Its ability 2075
  (`GA_Perk_Passive_MagicDamageReductionBuff`) waits for an effect of the hero with its hero row's tag (ubergraph offsets
  2177 and 2804; Elarion's `Bowguy.SelfDefenceBuff.Buff`, Celestial Veil). It applies effect 2855 The Dune's Grace until that
  effect ends (offsets 15 and 1791): MagicalIncomingDamageMultiplier MultiplyCompound by the row's
  `SetByCaller.DamageReduction` (offsets 362 and 408).
- Effect 2855 is game asset `GE_Perk_MagicDamageReductionBuff_Buff`.
- Syncing the aura at the hero's casts left it off at 74 magic hits on Vigour and Sylvie, each at 2.000 of the log's damage
  after mitigation.
- The hero rows' tags are not in the export.
- The rows:
  - `Perk.MagicDamageReductionBuff.AddditionalMagicReduction` 0.6, the rows of Elarion and Mara. Logs: magic hits on Mara
    under 1002855 have a median engine over log ratio of 1.667 and physical ones 1.000 (144 and 50 hits); on Elarion 2.778
    with Celestial Veil's own x0.6 (260 hits).
  - `Perk.MagicDamageReductionBuff.Warmaster.AddditionalMagicReduction` 0.75 (Helena).
  - `Perk.MagicDamageReductionBuff.Meiko.AddditionalMagicReduction` 0.85.
  - `Perk.MagicDamageReductionBuff.Sune.AddditionalMagicReduction` 0.85 (Xavian).
  - `Perk.MagicDamageReductionBuff.Lisa.AddditionalMagicReduction` 0.8 (Aeona).
  - `Perk.MagicDamageReductionBuff.VigorMosse.AdditionalMagicReduction` 0.5 (Vigour and Sylvie). Logs: magic hits under
    1002855 have a median engine over log ratio of 2.000 on Vigour (104 hits) and Sylvie (240), physical ones 1.00.

## Decision

- `TheDune.BuffEffectId` is 2855, and each row's value is a constant: `TheDune.MagicalIncomingDamageMultiplier`,
  `TheDune.HelenaMagicalIncomingDamageMultiplier`, `TheDune.MeikoMagicalIncomingDamageMultiplier`,
  `TheDune.XavianMagicalIncomingDamageMultiplier`, `TheDune.AeonaMagicalIncomingDamageMultiplier` and
  `TheDune.VigourSylvieMagicalIncomingDamageMultiplier`. `TheDune.MultiplierOf` has each hero's row in a switch on
  the hero's generated `HeroId` constant.
- `TheDune.Bind` adds the hero's aura to `Hero.LoggedSituationalAuras`. A replay applies and removes the aura at the log's
  events. A sim leaves it unapplied.

## Code

- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheDune.cs`: `TheDune.BuffEffectId`, `TheDune.MultiplierOf`, `TheDune.BuffOf`, `TheDune.Bind`
