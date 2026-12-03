# 0274. Aspect tests force the aspect's roll and read one cast on a bare hero

Status: Accepted

## Context

- Each aspect's rank values are in its generated class under `src/FellowshipSim.Core/Generated/Codex/Augmentation/`
  (`DebuffDamagePercentageByRank`, `BuffAddedWeaponCritChanceByRank`, `DamagePrimaryAttributeCoefficientByRank`,
  `PPMByRank`, `BuffWeaponCooldownToDurationByRank`, `HealthPercentageAsDamageByRank`,
  `DamageAccumulationPercentageByRank`, `SpiritPointsGainWeaponCooldownFractionByRank`).
- Amethyst Splinters (aspect 31): on Critical Damage, a share of that damage is dealt over 8 seconds. The splinter ticks
  every 2 seconds shortened by haste, each tick a quarter of its damage, one splinter per enemy.
- Tariq's Wild Swing never crits. Heavy Strike crits.
- Brave Machinations (aspect 48): the Weapon Ability's crit chance rises by rank, and a Weapon Ability crit reduces its
  Cooldown by a share of its default cooldown, once per cast. The bare hero has no crit chance.
- Diamond Strike (aspect 33): damage has a chance to conjure a Spectral Beam for a share of Main Stat. It applies an
  amplifying effect for 20 seconds, +40% damage to that target, stacking up to 5 times, and gains +35% damage per active
  Harmonious Soul stack. Each Harmonious Soul stack gives 0.6% Expertise, and Expertise raises the beam as it raises any
  hit. The beam is (1 + 0.35 x stacks) x (1 + 0.006 x stacks) times its base.
- Emerald Judgement (aspect 34): damage has a chance (procs per minute by rank) to conjure an Emerald Spike under the
  enemy hit for 800% of Main Stat.
- Martial Initiative (aspect 51): the Weapon Ability grants 10% increased Main Stat and 15% Damage Reduction for a share
  of its default cooldown. The functional sim has no incoming damage.
- Ruby Storm (aspect 35): targeted offensive abilities may spawn a storm hitting all enemies it touches for a share of
  Current Health. The functional sim keeps the hero at full health, so Current Health is max health.
- Sapphire Aurastone (aspect 32): the stone pulses 6 seconds after it appears (combat logs), then every 3 seconds while
  Spirit of Heroism lasts: 5 pulses in 20 seconds. An effect ends on its server frame. A hit at a pulse's instant goes to
  either pulse.
- Visions of Grandeur (aspect 47): activating the Spirit Ability reduces the Weapon Ability's Cooldown by a share of its
  default cooldown, and the Weapon Ability generates 2.5 Spirit Points x default cooldown / 30. Combat logs: 15 Spirit
  Points per Chronoshift (180 seconds).

## Decision

- Every aspect test with a chance (Diamond Strike, Emerald Judgement, Ruby Storm) forces the chance.
- `AspectAmethystSplinters` forces every cast to crit, and casts Heavy Strike for Tariq.
- `AspectBraveMachinations` reads the Weapon Ability's crit chance as the aspect's alone.
- `AspectDiamondStrike` expects the beam at (1 + 0.35 x stacks) x (1 + 0.006 x stacks) times its base.
- `AspectMartialInitiative` asserts the Main Stat buff and its duration.
- `AspectRubyStorm` expects the storm on every enemy in combat, with `Hero.ClassDamageTuning` like every hero hit.
- `AspectSapphireAurastone` times the second pulse's hits between the first two pulses, and checks pulse times within
  0.05 seconds.
- `AspectVisionsOfGrandeur` expects 2.5 Spirit Points x default cooldown / 30 per Weapon Ability cast.

## Code

- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectAmethystSplinters.cs`: `AspectAmethystSplinters`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectBraveMachinations.cs`: `AspectBraveMachinations`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectDiamondStrike.cs`: `AspectDiamondStrike`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectEmeraldJudgement.cs`: `AspectEmeraldJudgement`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectMartialInitiative.cs`: `AspectMartialInitiative`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectRubyStorm.cs`: `AspectRubyStorm`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectSapphireAurastone.cs`: `AspectSapphireAurastone`
- `tests/FellowshipSim.Tests/Functional/Gear/Aspects/AspectVisionsOfGrandeur.cs`: `AspectVisionsOfGrandeur`
