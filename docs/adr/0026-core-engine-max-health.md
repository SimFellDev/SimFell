# 0026. Max health is the hero record's formula, or the log's value in a replay

Status: Accepted

## Context

- Every hero's max health is (BaseHealth + Stamina x StaminaToMaxHealthMultiplier) x InstanceMaxHealthMultiplier
  (Blueprint `ui/inventory/character_stats_entry/Get Real Base Health Value`, offset 513). `InstanceMaxHealthMultiplier`
  is a float of `CRBasicAttributeSet` that no asset sets, and its native writers are unread.
- Combat logs: InstanceMaxHealthMultiplier is 1 for every player with no other max health term in data/fights
  (yMAZVJL9hTpFjqbC fight 7 Helena 50064 against 50103, Y4wpb2f3gc8LqJDX fight 14 Gunde 30610 and Xavian 38850,
  g6zBdpvJCmh2HfrD fight 31 Xavian 47192).
- With `LegendaryStats.BloodOfTheUndyingMaxHealth`, the record's formula of the combatantinfo Stamina is within 1% of the
  log's maxHitPoints for each hero in three fights:
  - Aeona HgamNcX24tJ3qVQA #21, Hzc78X3TFPvMVnhb #3, PFtrX9RZJxmv1QfT #2
  - Ardeos 1cAfr4DvZKzMqV76 #10, 1p7AXmHfwV9CYMxR #30, 3ZFzwxmn4JaYqR12 #3
  - Elarion 3ZFzwxmn4JaYqR12 #1, 7Zmfx9gq6HjvThzc #1, 8vb2pTAhFQRcktaD #2
  - Gunde 2NwV9b6jdhFnzXJk #2, 8vb2pTAhFQRcktaD #2, CwmX2Tb8GA6hyc1v #8
  - Helena 1p7AXmHfwV9CYMxR #30, 8vb2pTAhFQRcktaD #2, HgamNcX24tJ3qVQA #21
  - Mara 3M2vWr8taxVfTQFY #53, CwmX2Tb8GA6hyc1v #8, dBgbn8wD1RxL7Kma #9
  - Meiko 2NwV9b6jdhFnzXJk #2, 3M2vWr8taxVfTQFY #53, 7Zmfx9gq6HjvThzc #1
  - Rime 1cAfr4DvZKzMqV76 #10, 3M2vWr8taxVfTQFY #53, BWFTRPJkz24QLjxM #2
  - Sylvie 8vb2pTAhFQRcktaD #2, CwmX2Tb8GA6hyc1v #8, gZdryvDb9th8XxqM #5
  - Tariq 1p7AXmHfwV9CYMxR #30, 2NwV9b6jdhFnzXJk #2, 3ZFzwxmn4JaYqR12 #1
  - Vigour 1cAfr4DvZKzMqV76 #10, 1p7AXmHfwV9CYMxR #30, 2NwV9b6jdhFnzXJk #2
  - Xavian 1cAfr4DvZKzMqV76 #10, 3ZFzwxmn4JaYqR12 #3, b649dhNptyW132Tm #5
- Combat logs: `MaxHealth` with the auras' modifiers on the whole value gives the logged health of each player of
  `RawGearStatsTests` within rounding.
- Measures on Helena and Sylvie (data/accuracy um-probe2 against um-probe): with a Stamina aura, a fixed part of
  BaseHealth over Blood of the Undying's multiplier gives a max health nearer the log's than BaseHealth times the
  multiplier, 0.99963 against 0.99962 for Helena and 0.99950 against 0.99948 for Sylvie.

## Decision

- `StatBlock.InstanceMaxHealthMultiplier` is 1.0.
- `StatBlock.BaseHealth` is the hero's health before Stamina (game data hero `baseAttributes` BaseHealth), and
  `StatBlock.StaminaToMaxHealth` is health per point of Stamina (game data hero `baseAttributes`
  StaminaToMaxHealthMultiplier). `Domain.Hero` and `Domain.PartyActor` set both from the actor's hero record.
- `StatBlock.LoggedMaxHealth` is the build's max health (a log's combatantinfo `health`) without Blood of the Undying's
  part, set by `Import.HeroImporter`. In a replay it is the log's value from the fight's start without the auras'
  MaxHealth modifiers, which `ReplayDriver.StartFromLoggedMaxHealth` takes out.
- `StatBlock.LoggedBaseHealth` is the part of `LoggedMaxHealth` with no Stamina scaling: BaseHealth over Blood of the
  Undying's multiplier when the logged value had the legendary's part taken out, else BaseHealth.
- `StatBlock.MaxHealth` is the maximum health before the auras' MaxHealth modifiers (`Domain.Hero.MaxHealth` and
  `Domain.Health.Max` have them): `LoggedMaxHealth` in a replay, else (BaseHealth + Stamina x
  StaminaToMaxHealthMultiplier) x `InstanceMaxHealthMultiplier`.
- `StatBlock.MaxHealthWithStamina` multiplies the Stamina part of max health (all of it but BaseHealth) by
  `staminaFactor`. A `LoggedMaxHealth` is `LoggedBaseHealth` plus its Stamina part. An actor with no hero record (no
  Stamina to max health multiplier) has `MaxHealth` unchanged.

## Code

- `src/FellowshipSim.Core/Engine/StatBlock.cs`: `StatBlock.InstanceMaxHealthMultiplier`, `StatBlock.BaseHealth`,
  `StatBlock.StaminaToMaxHealth`, `StatBlock.LoggedMaxHealth`, `StatBlock.LoggedBaseHealth`, `StatBlock.MaxHealth`,
  `StatBlock.MaxHealthWithStamina`
