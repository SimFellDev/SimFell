# 0129. Runic Aegis and Shadow Lord's Weakness change one ability's hits

Status: Accepted

## Context

Runic Aegis is effect 3033 (GE_MC_BossGuardian_Runes_RuneEffect). Xurath, Fist of the Warden's Unholy Hymn (ability
2177, GA_MC_BossGuardian_Runes) puts it on each player standing on a rune during the 8 s cast. Its one modifier is
IncomingDamageMultiplier MultiplyCompound 0.01, row MC_BossGuardian.Runes.RuneDamageMultiplier ("When players stand on
rune."), with source tag requirement CustomAssetTags.MC.BossGuardian.Runes.Damage. That asset tag belongs to the Hymn's
hit (effect 3034) alone. The log ID of Unholy Hymn's hits is 2177. Logs: Unholy Hymn hits on players under 1003033 have
damage after mitigation 0.01 of the engine's without the term (1cAfr4DvZKzMqV76 fight 10, P1yMmDGAWhnHNXTQ fight 16,
YFXWfABdbaMRPV6Q fight 6: 12 hits on Vigour and Elarion, ratios 100.0 to 107.8).

Shadow Lord's Weakness is effect 2219 (GE_DungeonModifier_ShadowLord_TickingAoE_Debuff). Each pulse of the Emissary of the
Shadow Lord's aura (ability 1530, damage effect 2220) puts a stack on each player it hits, 30 stacks at most, 20 s. Its one
modifier is IncomingDamageMultiplier Multiplicitive 1.05 a stack, row
Shadowlord.TickingAoE.Debuff.IncomingAoEDamagePerStack, with source tag requirement
CustomAssetTag.DungeonModifiers.ShadowLord.TickingAoeDamageEffect. That asset tag belongs to effect 2220 alone. The log ID
of Shadow Lord's Aura pulses is 1530. The Multiplicitive stacking adds: the codex's value at 30 stacks is 2.5. Logs:
Helena's 71 hits of 1530 read the log's damage at a median of 0.784 without the term and 1.000 with it, at the log's
stacks (1p7AXmHfwV9CYMxR fight 30, XQHxvNmwRp8TcMJG fight 3).

## Decision

- `RunicAegis.Aura` and `ShadowLordsWeakness.Aura` have no modifier. Their term is on the one ability's hits alone, through
  `FactorOn`.
- A replay follows the log's aura and stacks (`PartyBuffs`) and multiplies the matching hits by `FactorOn`.
- `RunicAegis.HymnAbilityId` (2177) is the log ID of Unholy Hymn's hits. `RunicAegis.HymnDamageTakenFactor` (0.01) is
  effect 3033's modifier in the generated `XurathFistOfTheWardenGameCreature`.
- `ShadowLordsWeakness.AuraAbilityId` (1530) is the log ID of Shadow Lord's Aura pulses.
  `ShadowLordsWeakness.IncomingDamagePerStack` is effect 2219's modifier in the generated
  `EmissaryOfTheShadowLordGameCreature` (1.05). `ShadowLordsWeakness.FactorOn` gives 1 + 0.05 × n at n stacks.

## Code

- `src/FellowshipSim.Core/Dungeons/RunicAegis.cs`: `RunicAegis.HymnAbilityId`, `RunicAegis.HymnDamageTakenFactor`,
  `RunicAegis.Aura`, `RunicAegis.FactorOn`
- `src/FellowshipSim.Core/Dungeons/ShadowLordsWeakness.cs`: `ShadowLordsWeakness.AuraAbilityId`,
  `ShadowLordsWeakness.IncomingDamagePerStack`, `ShadowLordsWeakness.Aura`, `ShadowLordsWeakness.FactorOn`
