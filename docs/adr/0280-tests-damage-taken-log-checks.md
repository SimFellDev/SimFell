# 0280. Damage taken tests check the engine's terms against the combat logs and the game values

Status: Accepted

## Context

- A logged hit's target terms are its damage effect's preset flags and its school tag (binary 0x1450DB100 and
  0x145107A70, build 26320967).
- Arcane Volley (ability 749): a hit logged under 749 is effect 909, preset EnemyMagicalArea, with the Avoidance flag.
  The replay read the slot's first damaging effect, 908 (the DoT, EnemyMagicalOT, no Avoidance), and was 1.339 (Vigour),
  1.319 (Sylvie) and 1.152 (Aeona) of the log at 6a1cad6e. With 909's flags the hits of a hero with The Lake (Avoidance +
  0.2, effect 2853) and of a hero without it are both at 1.000: 114 of 140 hits with The Lake within 2%, 10 at 1.15 or
  more, and 31 of 32 without it. With the engine of 1d8b2b9f, before the Sylvie accuracy changes of its branch, the
  counts were 97 of 140 and 31 of 32.
- High Tide (ability 598, effect 716) and Shatter (ability 1529, effect 2218) are preset EnemyPhysicalArea with school
  tags EffectType.Magic.Water and EffectType.Magic.Earth. The magic pair needs its own flags, and the preset has them
  clear. The effects have no physical tag. With the magic pair the replay was 0.859 (Vigour), 0.850 (Sylvie) and 0.891
  (Aeona) of the log on High Tide at 6a1cad6e. With neither pair 218 of 258 hits are within 2% and 13 are at 1.15 or more
  (190 and 16 with the engine of 1d8b2b9f).
- The export's `schools` text differs from the damage effect's tag for Winter Cataclysm (ability 1834, effect 2529, text
  Magic, tag EffectType.Physical) and Sanguine Maelstrom (ability 2204, effect 3076, text Physical, tag
  EffectType.Magic.Blood). By the text the replay was 0.900 (Aeona, 1834) and 1.127 (Sylvie, 2204) of the log at
  6a1cad6e. By the tag 34 of 40 hits are within 2% (33 with the engine of 1d8b2b9f).
- Storm Shield (effect 2700) halves the hits on the player while it holds: the affix's tuning
  `ShieldBuff.IncomingDamageMultiplier` 0.5 (ability 1946). The export has that modifier on no effect's modifiers. The
  affix's package has it.
- The White Witch's Boon: Shield (effect 1002492) halves every hit on the player: its linked effect 2491's
  IncomingDamageMultiplier is 0.5. In 7Zmfx9gq6HjvThzc fight 1, Spiritual Surge on Meiko at 563,818 ms took 29,872,
  against the engine's 59,744 without the term.
- A logged `unmitigatedAmount` includes the crit.
- A hit with the player's health over its max has no health reading for the Resonating Soul gem's term.
- In the files of `DamageTakenLogTests`, Elarion has Sapphire power 1500 and Tariq 1625 (`combatantinfo`). Both have
  Resonating Soul - II (Sapphire node 8, 1000 power).
- Game data: an enemy's crit multiplier is 1.2 (`CT_CharacterBaseAttributes` `Default.BasicAttributeSet.CritMultiplier`),
  a value no log has confirmed. An enemy's crit chance is 0.
  Frost Ward 0.6, Shadow Ward 0.6, Chronoshift's Asha's Arcane Embrace 0.5 and Martial Initiative 0.85 are each an
  IncomingDamageMultiplier of type MultiplyCompound.

## Decision

- `DamageTakenLogTests.Mitigated_Of_A_Physical_Hit_Is_The_Logs` compares `SimulationContext.DealDamageTo` with the logs
  for one DPS hero in each of two whole-fight files. It takes the enemy hits of the auto attack preset on the player:
  landed, neither blocked nor absorbed, with no aura on the player of a formula-attribute effect, and with health at or
  under max. The formula effects are the effects of `codex-export/entities.jsonl` by log ID, plus
  `StormShield.Shield.LogId`. The logged `unmitigatedAmount` goes in as an ordinary hit, with the `combatantinfo` Armor
  and Resonating Soul - II at the health before the hit. The result's Mitigated is within 1% of the log's `mitigated`.
- `DamageTakenLogTests` treats an ability as an auto attack preset ability when the file logs a miss, dodge or parry
  (hitType 0, 7 or 8) for it from a source that is no player.
- `DamageTakenPresetLogTests` checks the preset flags and school tag against the Vigour, Sylvie and Aeona slices of
  data/fights, as engine over log damage after mitigation of each compared hit. A hit is compared where the log's sum
  holds, the outcome is the log's and there is no overkill. `Arcane_Volleys_Direct_Hits_Take_The_Area_Presets_Avoidance`,
  `A_Magic_Hit_Of_A_Physical_Area_Preset_Takes_No_School_Pair` and `The_School_Is_The_Effects_Tag` have the cases above.
  The school is the damage effect's tag, Physical tested first.
- `DamageTakenAuraTests` runs only with `DTAURA_HERO`. For each aura on 200 compared hits or more it combines, within
  each fight and ability, the engine over log ratio of hits with the aura over that of hits without it as
  sum E(with) / sum L(with) x r(without). It writes
  `data/research/tank-healer/damage-taken-terms/<Hero>-<label>.txt` (`DTAURA_LABEL`, default `auras`; `DTAURA_FOLDER`
  names another folder under `data/research/tank-healer`) and a `.tsv` of the hits with the `combatantinfo` Armor and the
  engine's Armor at each hit.
- `DamageTakenTermTests.The_White_Witchs_Boon_Shield_Halves_A_Hit` checks Boon: Shield's 0.5.
- `DamageTakenTests` checks the enemy crit multiplier 1.2, the enemy crit chance 0 and the four defensive auras'
  multipliers.
- Without the fights or the export each log test does nothing.

## Code

- `tests/FellowshipSim.Tests/DamageTakenLogTests.cs`: `DamageTakenLogTests.Mitigated_Of_A_Physical_Hit_Is_The_Logs`
- `tests/FellowshipSim.Tests/DamageTakenPresetLogTests.cs`: `DamageTakenPresetLogTests`
- `tests/FellowshipSim.Tests/DamageTakenAuraTests.cs`: `DamageTakenAuraTests`
- `tests/FellowshipSim.Tests/DamageTakenTermTests.cs`: `DamageTakenTermTests.The_White_Witchs_Boon_Shield_Halves_A_Hit`
- `tests/FellowshipSim.Tests/DamageTakenTests.cs`: `DamageTakenTests`
- `src/FellowshipSim.Core/Engine/DamageTakenFormula.cs`: `DamageTakenFormula.EnemyCritMultiplier`
