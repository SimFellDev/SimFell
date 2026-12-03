# 0173. A healer's import reads each party member's terms and Stamina from the fight's own log

Status: Accepted

## Context

The members take hits in a healer's sim alone. A fight with no damage scale has no terms.

A share outside 0 to 1 is no share of the hits. It comes from the other players healing more than the enemies' hits, as on
a member healed for damage of its own.

A `combatantinfo` Stamina is the gear's alone. It leaves out the base Stamina (`StatBlock.BaseStamina`), the gem power
overcap and Blood of the Undying, which the hero's own max health has (`HeroImporter`). In the logs the nine healer
fights' non-hero members read 0.87 to 0.91 of their health with the gear's Stamina. A line's text has whole numbers, and a
Stamina point is under 0.2% of a hero's health.

The log's `amount` of a party member's damage on itself has the absorbed part in it, so `amount + absorbed` counts that
part twice.

## Decision

- `PartyReader` writes a `party_member` block for each player of a whole-fight file other than the simulated player.
  Each block has the Stamina at which the hero's record gives the health of the player's `combatantinfo`
  (`PartyReader.StaminaOf`), plus Armor, primary stat and ratings. A player with no `combatantinfo` has the Stamina of its
  hits' health and no other stat key, so its other stats are the simulated hero's.
- In a healer's import each line also has the member's terms from the fight's own log (`PartyLevels` with
  `MemberDamageTakenAuras.All` left out). A tank member has its `damage_taken` class share where the class has
  `PartyReader.MinClassHits` landed hits outside those auras, and its hero's share for the others. Every member has its
  `sustain` where it has `PartyReader.MinSustainHits` hits and a share from 0 to 1, and its hero's otherwise.
- Only a healer's import of a fight with a damage scale has the members' terms.
- A sustain or class share outside 0 to 1 takes the hero's share.
- `PartyReader.StaminaOf` returns (health / `StatBlock.InstanceMaxHealthMultiplier` - BaseHealth) /
  StaminaToMaxHealthMultiplier, rounded to a whole Stamina. A
  member with no health in its `combatantinfo` keeps the gear's Stamina.
- `MemberDamageTakenAuras.All` has the log IDs of the auras a healer's sim puts on a party member from a source of its
  own, so a member's measured terms leave out the hits under them: Storm Shield, Martial Command's party buff and Grand
  Melee's friendly aura (the tank member's effects and the affix), every `PartyBuffs` party buff that changes the damage a
  member takes, and every aura of a healer hero's classes and of the legendaries that does.
- `MemberLevels.FormulaOutside` is the damage-taken formula's amount of the landed hits outside the excluded auras: the
  `unmitigatedAmount` times `DamageTakenFormula.ArmorMultiplier` of the member's `combatantinfo` Armor, for a hit whose
  preset has the Armor flag.
- `MemberLevels.Unabsorbed` has two entries: the sums of the landed hits' `unmitigatedAmount`, `amount` and `absorbed`
  with no absorb, and with an absorb and no pool left after the hit.
- `LogSelfDamage` is a party member's damage on itself of one of the hero's `Hero.MemberEffectLogIds` (Aeona's Stagger
  ticks): the member's actor ID, the amount, the part absorbs took, and the member's absorb pool after it
  (`LogSelfDamage.AbsorbLeft`, the log's `targetResources.absorb`, null for an event with none).
- `LogSelfDamage.BeforeAbsorbs` is `absorbed` plus the health lost (`LoggedHit.HealthLostOf`).

## Code

- `src/FellowshipSim.Engine/Replay/PartyReader.cs`: `PartyReader`, `PartyReader.Lines`, `PartyReader.WithTerms`,
  `PartyReader.StaminaOf`, `PartyReader.MinClassHits`, `PartyReader.MinSustainHits`
- `src/FellowshipSim.Engine/Replay/MemberDamageTakenAuras.cs`: `MemberDamageTakenAuras.All`
- `src/FellowshipSim.Engine/Replay/MemberLevels.cs`: `MemberLevels.FormulaOutside`, `MemberLevels.Unabsorbed`
- `src/FellowshipSim.Engine/Replay/LogSelfDamage.cs`: `LogSelfDamage`, `LogSelfDamage.AbsorbLeft`,
  `LogSelfDamage.BeforeAbsorbs`
