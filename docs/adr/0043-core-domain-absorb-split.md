# 0043. A hit divides evenly over a member's active absorbs, as the game binary does

Status: Accepted

## Context

The game binary's damage driver 0x1450DCF40 and its absorb loop 0x1450E4BE0 set how a hit on a member is taken by the
member's absorbs (data/research/tank-healer/absorb-driver/answer.md):

- The loop splits the hit by the active count (0x1450E4D99), lowers an absorb by share x scaler (0x1450E4E73), and takes
  remaining / scaler from an absorb that runs out (0x1450E4F06).
- Its passes take the absorbs by remaining / scaler, smallest first (sort 0x1450D4FE0). A pass therefore ends its first
  absorb or gives every absorb the share. An absorb at its end ends the pass, and the driver runs the target formula on
  the rest again with block zeroed and the pass on the absorbs left, up to 30 times (0x1450DD326 to 0x1450DD370). With
  the member's attributes unchanged inside the hit, the rest is unchanged and the amounts equal those of an even split.
- An absorb's deduction crit is rolled at 0x1450D90F0 and multiplied at 0x1450E4E5E.
- The hooks after the absorbs (driver 0x1450D4920) each change the health amount alone, and the log counts a hook's
  reduction as absorbed.
- Absorb effects stack `AggregateByTarget` with a `StackCountMax` of 1 (`GE_Sune_SingleTargetAbsorb_Absorb`).

## Decision

- `PartyMember.Absorbs` lists the member's absorbs in the order they came. A hit splits over those active at its time
  (`Absorb.IsActive`).
- `PartyMember.AddAbsorb` replaces the member's absorb of the same effect from the same caster. A dead member takes none.
- `PartyMember.TakeByAbsorbs` divides the hit evenly over the active absorbs. Each absorb's amount drops by its share
  times its scaler. An absorb with less than that left takes the share its amount covers and ends, and the rest of its
  share divides evenly over the absorbs left. Absorbs run out or past their end leave the list.
- The scaler of a hero's absorb is its consumption scaler times `DamageTakenFormula.AbsorbDeductionCritScaler` in a hit
  whose crit roll of the absorb succeeds. `TakeByAbsorbs` rolls one crit per absorb per hit
  (`IOutcomeSource.RollAbsorbCrit`), at `DamageTakenFormula.AbsorbCritChance` of the hero caster's crit chance, and keeps
  the result in `Absorb.ScalerInHit`.
- Each absorb of a hero's that took a part raises the hero's `Hero.OnAbsorbed` once with the part it took.
- `PartyMember.HitReductions` is raised in `SimulationContext.DealDamageTo` after the absorbs, with the amount for the
  member's health. A handler returns the part it removes, and the next handler sees the amount less that part.
- `PartyMember.TakeMitigatedDamage` takes damage with its mitigation already in the amount (a replay's hit from another
  player): the member's absorbs take their part through `TakeByAbsorbs`, and its health loses the rest.
- `PartyMember.TakeLoggedAbsorbedPart` applies a replay's logged part of a hit that an absorb took, where the replay
  deals the member no hit. The absorb's amount drops by the part times its consumption scaler and its crit roll, as in
  `TakeByAbsorbs`, down to 0, and the hero caster's `Hero.OnAbsorbed` is raised with the part.

## Code

- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.Absorbs`, `PartyMember.AddAbsorb`,
  `PartyMember.TakeByAbsorbs`, `PartyMember.HitReductions`, `PartyMember.ReduceHit`, `PartyMember.TakeMitigatedDamage`,
  `PartyMember.TakeLoggedAbsorbedPart`
