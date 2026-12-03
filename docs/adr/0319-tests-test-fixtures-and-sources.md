# 0319. Gear, gem, Gunde and Helena tests take their characters and values from logged fights and game data records

Status: Accepted

## Context

- `GearTests.Combatant` is Rime's gear as FellowshipLogs gives it. Its last item, 5815, is an active relic of item level 0.
  Game data has no gear item of it.
- The values of `GemPowerTests` are numbers of the powers' records: codex gem abilities 298 to 347, effects 1923 to 1969 and
  relic passive 782 (Gilded Broach).
- `GemSourcesTests.Combatant` has the gems and gem power bonuses of the gear of player neteX in Cf7npHNzRmALFJQy fight 1,
  with Covetous Greed's Orb of Hidden Riches (item 5921), and the gem power the log gives for each colour.
- The Gunde Rend tests follow the Blueprint bytecode of build 26320967: the Rend debuff's stacks, Massacre's stacks,
  Bloodbound Spirit's share, Sundered Flesh and Owed in Blood's saved damage.
- `Fixtures/gunde_character.json` is the Gunde of Y4wpb2f3gc8LqJDX fight 25 (Culex), as the replay imported it. Its gear
  procs deal damage of their own on a hit.
- `Fixtures/helena_character.json` is the Helena of 1p7AXmHfwV9CYMxR fight 30 (Roots), as the replay imported it.
- `MonteCarloSimulator` builds its hero from the factory it is given. `HelenaTalentSmokeTests.Run` gives it one hero, the one
  the test holds and attaches `Auras.OnGained` to.
- `DamageTakenFormula.ArmorMultiplier(539)` is 0.708, from WP03's formula test.
- The build of mThk4v1f8WGbBd7Q fight 1 is a Helena with The Oak and Stoic's Teachings - II (Diamond 1000, Armor +120). Its
  Armor of 1855 is (1364 + 120) x 1.25. Gleaming Shield's stacks scale the gear's Armor of 1364 alone: 10 stacks give
  (1364 + 409.2 + 120) x 1.25.

## Decision

- `GearTests.A_Log_Gives_Each_Item_In_Its_Slot_With_Its_Tempers` expects 7 gear pieces from the 8 items of
  `GearTests.Combatant`.
- `GemPowerTests` states each value as a literal of its record.
- `GemSourcesTests` reads `GemSourcesTests.Combatant` through `CharacterReader.FromCombatantInfo` as player neteX.
- `GundeRendTests` and `GundeTalentSmokeTests` import `Fixtures/gunde_character.json`. The Sundered Flesh test of
  `GundeRendTests` records each Rend hit together with the enemy's health before it, since the gear procs change that health.
- `HelenaTalentSmokeTests` imports `Fixtures/helena_character.json`, and keeps the fixture's legendary unless the test gives
  others. `HelenaTalentSmokeTests.Run` runs the simulator with `degreeOfParallelism` 1.
- `HealerPartyTests.Another_Members_Hit_Goes_Through_The_Formula_With_Its_Armor` expects 708 from a physical area hit of
  1000 on the Elarion member of Armor 539.
- `HelenaDefensiveTests` checks the Gleaming Shield stacks on the mThk4v1f8WGbBd7Q fight 1 build: a buff modifier of
  0.03 x 1364 per stack, and an Armor of (1364 + 409.2 + 120) x 1.25 at 10 stacks.

## Code

- `tests/FellowshipSim.Tests/GearTests.cs`: `GearTests.Combatant`, `GearTests.A_Log_Gives_Each_Item_In_Its_Slot_With_Its_Tempers`
- `tests/FellowshipSim.Tests/GemPowerTests.cs`: `GemPowerTests`
- `tests/FellowshipSim.Tests/GemSourcesTests.cs`: `GemSourcesTests.Combatant`
- `tests/FellowshipSim.Tests/GundeRendTests.cs`: `GundeRendTests`, `GundeRendTests.Fight`
- `tests/FellowshipSim.Tests/GundeTalentSmokeTests.cs`: `GundeTalentSmokeTests.Import`
- `tests/FellowshipSim.Tests/HelenaTalentSmokeTests.cs`: `HelenaTalentSmokeTests.Character`, `HelenaTalentSmokeTests.Import`,
  `HelenaTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/HealerPartyTests.cs`: `HealerPartyTests.Another_Members_Hit_Goes_Through_The_Formula_With_Its_Armor`
- `tests/FellowshipSim.Tests/HelenaDefensiveTests.cs`: `HelenaDefensiveTests`
