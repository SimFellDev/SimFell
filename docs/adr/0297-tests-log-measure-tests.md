# 0297. Log measure tests compare the engine's heals, shields, auras and stats with the combat logs of data/fights

Status: Accepted

## Context

- Lashing Stormkick's heal (1106) on Meiko, over the Meiko slices of data/fights: a kick's hits span up to 3 ms, and its
  one heal is at the last of them. Of 3,767 heals, 3,715 are 0.5 × the summed `amount` of the kick hits (1106 and 2310) in
  the 4 ms up to the heal within 1%, and 3,295 are 0.5 × the hits of the 2 ms up to it.
- Meticulous Runesmith's shield (effect 2289, log ID 1002289), over the Vigour slices of data/fights, each `applybuff` by
  the Vigour at a Dawnbreaker Orb heal on that player:
  - A first shield has no earlier 1002289 event on the player, or a `removebuff` of the Vigour as the player's last
    1002289 event. It is 0.5 × the heal's `amount` + `overheal`: 4,725 of 4,729 first shields within 1%.
  - A shield added to one running is at most 9 × Intellect × (1 + Expertise), each of the replayed Vigour at the heal. Of
    17,741 added shields, 16,391 are at that cap within 1% and 17,582 above 9 × Intellect. 314 are above the cap, and 11
    of those are half the heal.
  - Of the 7,552 added shields with half the heal above the cap, 7,313 are at the cap and 11 at the half.
  - With the engine of 1d8b2b9f, before Martial Initiative came at the weapon ability's commit (14,624 at the cap with
    that change alone) and before the crit sigils took heal crits, 2,293 added shields were above the cap, most by 3% or
    10% (an Intellect aura of the log's).
- Natural Selection is effect 2731: Stamina × 1.25, removed at its Sylvie's death. Over the Helena, Meiko and Xavian slices
  of data/fights its first event on a player is a removal. It was up as the fight began, so the combatantinfo's max health
  has it. In the spans from its removal to its return the log's `maxHitPoints` falls to 0.81 of its value. An exact replay
  without the aura kept the max health at 1.23 of the log's in those spans
  (data/research/tank-healer/tank-residue/Helena-tr1.txt).
- Oblivion's Embrace's shield (effect 2736, log ID 1002736), over the Aeona slices of data/fights: each `applybuff` by the
  Aeona at an Oblivion heal on a player with the shield running (no earlier `removebuff` of the Aeona as the player's last
  1002736 event). Its `absorb` caps at 0.15 × the heal's `maxHitPoints` × (1 + Expertise), the Expertise of the replayed
  Aeona at the heal.
- Entropic Burst's stacks relay their ticks as Entropy's Claim's heals. The replayed Aeona's heals before each Oblivion
  heal change the Oblivion's Embrace counts:
  - 56,406 running shields and 27,523 at the cap; 27,519 at the cap with the eruption's enemies from the nearest group of
    its tick hits, before `LoggedApplications`.
  - 56,405 and 27,527 once Adrenaline Rush took non-crit direct hits and heals alone
    (`GA_GemBonus_HastePercentageBonusWhenTargettingUnhealthyTargetMedium`'s exact wait). That change moves the haste.
- The Dune's Grace (1002855) and The Wolf's Guile (1002857), over the Vigour, Sylvie and Aeona slices of data/fights: each
  aura comes with the hero's defensive ability, between the hero's casts. Synced at the casts alone, the engine lacked The
  Dune's Grace at 74 magic hits under the log's aura, each at 2.000 of the log's damage after mitigation, and had it at 40
  hits outside the log's aura, each at 0.500.
- A character read from a log has the gear's raw stats. The engine adds the base stats, stat enchants, gem nodes, sigils
  and relics.

## Decision

- `LashingStormkickHealLogTests`: the exact replay's heal waits for the kick's hits landing after the kick
  (`LashingStormkick.ReplayHealGatherSeconds`). 2,883 of its heals pair with a log heal, 3 have none, and 2,875 pairs are
  within 1% of the log's.
- `MeticulousRunesmithLogTests` counts the first and added shields against the half heal and the cap above.
- `NaturalSelectionLogTests`: with the aura the replay's max health is within 1% of the log's at 208 of Meiko's 208
  readings in the spans on patch 5.2.0, and at 344 of Helena's 356 and 12 of Xavian's 12 on patch 0.5.1.0.
- `OblivionsEmbraceLogTests` asserts 56,405 running shields, 27,527 at the cap within 1%, 452 above it and 35,616 above
  0.15 × max health.
- `ProtectiveEnchantAuraLogTests`: the replay applies and removes each aura at the log's events, and each hit reads the
  engine's aura at the hit. Two hits under The Dune's Grace are at 2.000, both Sylvie's: 6kgmhLZnRB73H2zP fight 1 at
  810.855 s, ability 633, with the log's aura up from 804.845 s and the engine's down, and TV8Bqb42jdLnF1JY fight 5 at
  483.515 s, Calamity Rift (1000928).
- `RawGearStatsTests`: the stats a character starts a fight with equal the log's combatantinfo totals, so a bonus changed
  in its own class (a gem node's rating) fails the test once it no longer matches the game. The fixture is four players
  of patch 0.5.0.0 with no party buff on their Stamina: c6QH41C2dYq7P3zb fight 13, RCKJm2rFjYMkyLAv fight 10,
  Rzg1nQNHpm2fhYtB fight 19 and jHDC613ZzbTYR8wW fight 21.
- Each test with the slices of data/fights does nothing without the fights.

## Consequences

- A change to the replayed Aeona's heals or haste before an Oblivion heal moves `OblivionsEmbraceLogTests`' counts.

## Code

- `tests/FellowshipSim.Tests/LashingStormkickHealLogTests.cs`: `LashingStormkickHealLogTests`
- `tests/FellowshipSim.Tests/MeticulousRunesmithLogTests.cs`: `MeticulousRunesmithLogTests`
- `tests/FellowshipSim.Tests/NaturalSelectionLogTests.cs`: `NaturalSelectionLogTests`
- `tests/FellowshipSim.Tests/OblivionsEmbraceLogTests.cs`: `OblivionsEmbraceLogTests`
- `tests/FellowshipSim.Tests/ProtectiveEnchantAuraLogTests.cs`: `ProtectiveEnchantAuraLogTests`
- `tests/FellowshipSim.Tests/RawGearStatsTests.cs`: `RawGearStatsTests`
