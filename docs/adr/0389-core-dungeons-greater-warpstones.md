# 0389. Greater Warpstones slows cooldowns and Spirit

Status: Accepted

## Context

- Game data, build 27271866: dungeon affix 35 applies effect 3370 (Warping Burden). It is infinite, has the tag
  `EffectType.Harmful`, and has three `Multiplicitive` modifiers: CooldownRecovery 0.9, SpiritGenerationDamage 0.75 and
  SpiritRegenPeriod 1.25.
- The affix's text: "The presence of Warpstones reduces the cooldown of abilities by 10%". CooldownRecovery is a rate
  in the game data's other effects: Topaz Winds (effect 102, 1.3) has "Your cooldowns are counting down faster".
- Report 6MzG2Ffjq1Hb7ZcL, the same four heroes in fight 6 (affixes 35, 4, 6) and fight 7 (affixes 14, 4, 6). The shortest
  time between two casts, with the pairs around a warp left out: Meiko's Shatter Earth 41.84 s and 37.77 s, Sylvie's
  Enfeebling Rootsap 42.97 s and 38.57 s, one Rime's Flight of the Navir 60.04 s and 53.09 s. 1 / 0.9 is 1.11. Al'zerac's
  Shackle is a weapon ability, outside Cooldown Recovery: 28.86 s and 29.45 s.
- Spirit in fight 6: 0.168 to 0.194 of the Spirit Points of the health lost, against 0.25 in other fights, and 0.69 to
  0.85 Spirit each 3 s, against 1.
- The log has `refreshdebuff` events of Warping Burden (1003370), and no `applydebuff`.

## Decision

- `GreaterWarpstones.WarpingBurden` has the three modifiers. Each adds to the other modifiers of its attribute
  (`StatModifier.Increased`), so a hero's cooldown rate is 0.1 lower.
- `StatType.SpiritGenerationDamage` multiplies the Spirit from the health of enemies (`Hero.EarnSpiritPoints`), and
  `StatType.SpiritRegenPeriod` the 3 s of the Spirit regeneration.
- `GreaterWarpstones.Begin` starts the Spirit regeneration again, because `Hero.BeginFight` schedules the first one
  before the affix begins.
- `GreaterWarpstones.ApplyToHero` adds the aura to `Hero.PassiveAuras`: `ReplayDriver.Run` resets the hero, and a reset
  applies the passive auras.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/GreaterWarpstones.cs`: `GreaterWarpstones.WarpingBurden`,
  `GreaterWarpstones.Begin`, `GreaterWarpstones.ApplyToHero`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.EarnSpiritPoints`, `Hero.RestartSpiritRegeneration`
- `src/FellowshipSim.Core/Engine/StatBlock.cs`: `StatType.SpiritGenerationDamage`, `StatType.SpiritRegenPeriod`
