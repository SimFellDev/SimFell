# 0117. The Wolf's Guile comes from the log's events

Status: Accepted

## Context

- The Wolf is protective enchant 63: the defensive ability heals the hero and grants damage reduction for a time. Its ability
  2076 (`GA_Perk_Passive_InstantHealDamageReductionBuff`) waits for the commit of a hero ability with its hero row's tag
  (ubergraph offset 1084; Elarion's `Bowguy.InstantMarkTarget.Ability`). It applies effect 2857 The Wolf's Guile for
  `ProtectiveEnchantDuration` seconds (`Perk.InstantHealDamageReduction.Duration`, offset 369): IncomingDamageMultiplier
  MultiplyCompound by the row's tier (offset 189), with a heal of the tier's share of max health (effect 2856).
- Effect 2857 is game asset `GE_Perk_InstantHealDamageReductionBuff_Buff`.
- The hero rows' tags are not in the export (Hero To Data Map). From the bytecode of build 27271866 and the logs, the trigger is
  Wildfire (1267) for Ardeos, Rupture (2293) for Gunde, Flight of the Navir (1009) for Rime and Thunder Call (1235) for
  Tariq, and the heal is 25%, 25%, 30% and 25% of max health.
- The tiers:
  - `Perk.InstantHealDamageReduction.Big.IncomingDamageScaler` 0.85 (Meiko and Rime).
  - `Perk.InstantHealDamageReduction.Medium.IncomingDamageScaler` 0.88 (Mara, Ardeos, Gunde and Tariq).
  - `Perk.InstantHealDamageReduction.Small.IncomingDamageScaler` 0.9 (Helena, Xavian, Elarion, Vigour and Sylvie). Logs:
    Elarion's hits under 1002857 have a median engine over log ratio of 1.111 on magic hits and 1.115 on physical ones (184
    and 417 hits, 25 fights).
  - `Perk.InstantHealDamageReduction.XSmall.IncomingDamageScaler` 0.94 (Aeona).

## Decision

- `TheWolf.BuffEffectId` is 2857, and each tier is a constant: `TheWolf.BigIncomingDamageMultiplier`,
  `TheWolf.MediumIncomingDamageMultiplier`, `TheWolf.SmallIncomingDamageMultiplier` and
  `TheWolf.XSmallIncomingDamageMultiplier`. `TheWolf.MultiplierOf` has each hero's tier in a switch on the
  hero's generated `HeroId` constant.
- `TheWolf.Bind` adds the hero's aura to `Hero.LoggedSituationalAuras`. A replay applies and removes the aura at the log's
  events. A sim leaves it unapplied.

## Code

- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheWolf.cs`: `TheWolf.BuffEffectId`, `TheWolf.MultiplierOf`, `TheWolf.BuffOf`, `TheWolf.Bind`
