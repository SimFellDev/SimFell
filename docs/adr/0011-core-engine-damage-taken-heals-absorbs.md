# 0011. A party member's damage taken, heals and absorbs follow the game's native formulas

Status: Accepted

## Context

- The game's gather of the target's attributes captures an attribute only under its flag (binary 0x1450DB100, formula
  0x145107A70, build 26320967).
- In the native driver 0x14508F330 (0x14508F6A2 to 0x14508F73F, build 27271866), the absorbs take from the hit x
  max(DamageMitigationScale, 0), and a scaled hit of 0 skips them.
- Under Decree of the Sun (effect 2557) in JwTgytkjcd3YmxWH fight 19, the hits from 32,352,839 to 32,353,041 have an
  `absorbed` of 0 and leave Xavian's absorb pool at 4,996.
- The incoming chances apply each under its flag (native 0x1450DB760, then 0x1450E3100). Dodge, parry and block chances
  are 0 while the member casts or channels (binary 0x1450E324F). The enemy's crit chance is capped at 1 (0x1450DB7C1).
- The heal formula 0x145107770 multiplies the spread (0x1451077A0), IncomingHealSign and IncomingHealMultiplier
  (0x145107803, 0x145107811), HealScale, the crit (0x145107822, grievous 0x14510782D), (1 + Expertise) (0x145107844), the
  partial tick factor (0x145107878) and BalancingHealAura (0x145107883), with no rounding and no read of the member's
  damage reduction. The overhealing is the part above max health (0x1450DED34).
- The absorb amount is coefficient x attribute x (1 + Expertise) x OutgoingAbsorptionMultiplier (native 0x14521C000 and
  0x14521C037 of `CrAddOnAbsorbValue` 0x14521BE40) x the member's IncomingAbsorptionMultiplier (0x14521BFF6).
- Martial Command's party buff and Grand Melee's friendly aura are the school's incoming damage multipliers.
- A damage pattern's amounts are unmitigated. A replay has the log's auras of the tank on the hero (`PartyBuffs`).

## Decision

- `DealDamageTo` applies the damage-taken formula in this order, each `EffectCalculationFlags` term only under that
  flag of the hit's preset:
  1. The outcome from `IOutcomeSource.ResolveIncomingHit` with `IncomingChances`: a miss, dodge or parry is 0, and a crit
     is the raw amount x `EnemyTarget.CritMultiplier`.
  2. Armor: x `DamageTakenFormula.ArmorMultiplier` of `StatType.Armor`.
  3. Avoidance: x clamp(1 - Avoidance, 0, 1).
  4. IncomingMultipliers: x `StatType.IncomingDamageMultiplier` x `PartyMember.IncomingDamageFactors`. Then x
     `OwnDamageTaken`. A member with no `TankShares` also takes a living tank member's
     `TankMemberEffect.AllyDamageTaken` under the school's incoming multiplier flag, and `AllyMagicDamageTaken` for a
     magic hit.
  5. The school's pair (`SchoolPair`), each term under its own flag: Physical is clamp(1 - PhysicalDamageReduction, 0,
     1) x PhysicalIncomingDamageMultiplier, and Magic is clamp(1 - MagicDamageReduction, 0, 1) x
     MagicalIncomingDamageMultiplier. A magic hit of a preset with the magic flags clear (High Tide's
     `EnemyPhysicalArea`) takes no pair.
  6. AoeMultiplier: x `AoeIncomingDamageMultiplier`.
  7. A blocked hit: `DamageTakenFormula.Blocked`.
  8. `DamageMitigationScale`: x max(the scale, 0).
  9. For an amount above 0, the absorbs outside the member's list (`ExternalAbsorbs`) take their part, then the member's
     `Absorbs` take theirs of the rest.
  10. `Health.Lose` of the result.
- A member with `TankShares` takes the hit with only the `DamageTakenFormula.TankShareFlags` flags the hit has. Its
  amount after the outcome is multiplied by the share of the hit's class (`DamageTakenShares.ClassOf`), and the share's
  part counts as mitigated. The share is the tank's own mitigation and self-healing. The hit keeps the flags of the
  incoming multipliers and the school pair, so the hero's auras and absorbs on the member act on the rest.
- A DPS member's own mitigation and healing (`OwnDamageTaken`, `Sustain`) and a living tank member's auras on the other
  members apply to every enemy hit. The tank terms are skipped when `Player.FollowsLog`.
- `TankMemberEffect.AllyDamageTaken` and `AllyMagicDamageTaken` multiply under the school's incoming multiplier flag.
- Each attribute is the member's base (`MemberStat`) with the modifiers of its actor's auras. The bases are the actor's
  `StatBlock.Armor`; the dodge, parry and block chances and `IncomingDamageMultiplier` of the member's
  `PartyMember.Record`; `DamageTakenFormula.BlockDamageReductionMultiplier`; the actor's `StatBlock.MaxHealth`; 0 for the
  reductions and Avoidance; 1 for the other multipliers.
- A dead member takes no hit: the result is 0 and nothing rolls.
- `ApplyHeal`: the heal is the amount (the caster's terms: coefficient, attribute, Expertise, HealScale,
  BalancingHealAura) x the crit multiplier on a crit x the spread x the member's `StatType.IncomingHealMultiplier`. A crit
  chance above 1 is a grievous crit: crit multiplier + (crit chance - 1) x `GrievousCritScalar`. `Health.Restore` takes
  the heal up to max health, and the rest is overhealing. The caster raises `Hero.OnHealingDone` and the member
  `PartyMember.HealingTaken`. A heal on a dead member restores nothing, rolls nothing and raises nothing.
- `ApplyAbsorb`: the absorb is the caster's terms x the member's `IncomingAbsorptionMultiplier`. It replaces the
  member's absorb of the same effect from the same caster. Its hits' shares are taken at `consumptionScaler`
  (`Absorb.ConsumptionScaler`). It ends at its duration with its unused amount, or when a hit uses it up. A dead member
  takes none, and the result is null.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.DealDamageTo`, `SimulationContext.SchoolPair`,
  `SimulationContext.IncomingChances`, `SimulationContext.MemberStat`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.ApplyHeal`, `SimulationContext.ApplyAbsorb`
