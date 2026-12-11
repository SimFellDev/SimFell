# Vigour: what the combat logs and the game data show

The 24 Vigour slices of `data/fights` of the current patch's level (`data/research/tank-healer/log-research/meta.tsv`).
Game data is of build 26320967 (game-data-authority, Blueprints of `Game/Abilities/Heroes/Vigor/`).

## Resources

- Mana is resource type 1 in hundredths: 144000 at 1440. The record's ManaRegenRate is 0.0005 of the max per 0.1 s in
  combat (7.2 a second) and 0.0036 out of combat; Spirit of Heroism multiplies it by 6.
- Radiant Runes are resource type 2 in hundredths: 6 at most, 3 at the pull.
- Rune gains: Dawnflare 0.2 a cast; Radiant Blast 0.3 a cast that hits an enemy; Dawnbreaker Orb 0.08 a heal or hit on the
  outward pass and none on Light's Reverence's return; Soulbrand 0.0375 a tick (a partial tick its share); Spirit Refund 1.
- An echo of Rune of Renewal gains echo / (16 × Intellect × (1 + crit chance + Haste + Expertise + Spirit)) runes
  (`Vigor.MetaResource.SingleResourceIntellectCoefficient` 16 of ability 999's `generates`;
  `BFL_Vigor.Vigor_AddEchoAbsorbEffect` offsets 527 to 1747, game-data-authority).
- Soulbrand's ticks also gain 0.00125 of the max Mana each.

## Heals

- Every heal ID crits as the hero's crit chance gives; Dawnbreaker Orb's heals crit 51.5% and Radiant Blast's 50.9% over the
  24 slices, so the orb has no crit bonus.
- Members healed a cast (the heals of a cast over its casts in the cast's server frame, 24 slices,
  `data/research/tank-healer/wp15-vigour/members.txt`): Radiant Blast 3.071 (3,451 casts; 1, 2, 3 and 4 members: 95, 662,
  1,592, 1,101; 1cAfr4DvZKzMqV76 fight 10 3.274, D1fBhVPkwYKXWbpr fight 1 3.000), Circle of Light's first pulse 3.182 (1,415
  casts; 1cAfr4DvZKzMqV76 fight 10 3.225, D1fBhVPkwYKXWbpr fight 1 2.473), Ceremony of Light's second pulse 2.996 (901
  casts, 4.9 to 5.1 s after the cast; 1cAfr4DvZKzMqV76 fight 10 2.947, Prvc4XmbdHBaVRKy fight 12 3.468), Avatar of Light 4
  (92 of 92 casts).
- Dawnbreaker Orb: 6.327 heals a cast (19,221 over 3,038 casts), at most 4 members a cast
  and a member up to 3 times. Its heals and hits by
  their seconds after the cast (`data/research/tank-healer/wp15-vigour/orb-offsets.txt`): the outward pass to 2.75 s, few
  from 2.75 to 4.25 s, the return from 4.25 s to 7.25 s. Each Vigour of the 24 slices has Light's Reverence.
- Dawnbreaker Orb hits each enemy by itself, so a cast's hits grow with the enemies in combat. Hits for each enemy alive
  through the window, over the 502 casts of Light's Reverence wearers with no orb cast 7.4 s before or after, in the
  whole-fight files: 0.885 in the first 2.75 s (2,367 hits on 2,674 enemies), 0.087 from 2.75 to 4.25 s (241 on 2,771) and
  0.699 from 4.25 to 7.3 s (1,881 on 2,691). On bosses alone: 0.922, 0.005 and 0.820. Without Light's Reverence (213
  casts): 0.918, 0.015 and 0.146. A cast with one enemy through it has 1.92 hits in the player files (304 casts), with 4
  8.6, with 20 42.4.
- The orb's heal scale (effect 1310, `GMMC_Vigor_SkillshotAoeProjectile_HealScaling`) is the member's
  StaminaToMaxHealthMultiplier over Vigour's, from 0.5 to 2 (rows `OutputScaling.Healing.ResultMin` and `ResultMax`); its
  damage scale (effect 1311, `GMMC_Vigor_SkillshotAoeProjectile_DamageScaling`) the enemy's max health over
  (max(difficulty health scale, 1) × Vigour's StaminaToMaxHealthMultiplier × 1500), from 0.5 to 2.5 (rows
  `OutputScaling.Damage.FactorDivider`, `ResultMin` and `ResultMax`).
- A dungeon fight's enemy has the dungeon's difficulty, so its orb scale is of the creature's own health: 0.818 on Ancient
  Koros (64,028.65 of 78,237) and 0.5 on a Coldbrine Fiend (7,857.38).
  The logged orb hits of six fights read 1.020 (normal) and 1.014 (crit) of the engine's with the run's
  difficulty (4,865 and 4,850 hits).
- Rune of Renewal's echo (1001328) is 0.35 of the raw heal (amount + overheal) of Greater Heal, Circle of Light, Radiant
  Blast, Avatar of Light, Dawnbreaker Orb and the rune's own direct heal on a member with a rune, in the heal's millisecond;
  no heal over time and no echo echoes. The rune's heal of its cast lands before the rune. Radiant Soul makes it 0.4375,
  Shining Blast ×4 on Radiant Blast's, and a rune cast under Runic Proliferation ×1.2 (1cAfr4DvZKzMqV76 fight 10 @ 25.355:
  5,517 of 12,609). The echo neither crits nor spreads, and a crit heal's echo has the crit in its raw heal
  (1cAfr4DvZKzMqV76 fight 10 @ 24.354: 11,330 and 4,957; @ 25.355 a crit of 25,631 and 11,213).
- Rune of Renewal on a member is effect 1316 for 30 s (tuning `GMMC_Vigor_SingleTargetChargedHot_Duration_C`).
- Greater Renewal: Rune of Renewal's direct heal on a member with the rune is ×2 (1cAfr4DvZKzMqV76 fight 10: 11,330 on a
  member with the rune @ 24.354, 3,005 at 0.6 power on one without it @ 1.472).
- Greater Heal is never cast in the 24 slices.
- Amethyst Splinters' heal half (1000100) follows each crit heal: 2,363 ticks in 1cAfr4DvZKzMqV76 fight 10.

## Absorbs

- Luminous Barrier (1001321): 12.128 × Intellect × (1 + Expertise), consumption scaler 0.5 (ability 996's tooltip "Damage
  absorbed by Luminous Barrier is reduced by 50%", placeholder `LuminousDmgRed` 0.5); Residual Luminosity (1002838, ×0.95
  damage taken, 15 s, from ability 996's tooltip) follows its replacement, its end and its use in full.
- Meticulous Runesmith (1002289) on each orb heal: a first shield is half the heal (4,725 of 4,729 within 1%), and a shield
  added to one running is min(old + added, 9 × Intellect × (1 + Expertise)): 14,455 of 17,741 are at that cap within 1%,
  and 17,586 are above 9 × Intellect. With the half above the cap, 6,424 of 7,654 are at the cap and 65 at the half
  (`MeticulousRunesmithLogTests`, the Vigour slices of patch 0.5.1.0). 1cAfr4DvZKzMqV76 fight 10: a cap of 4,353 at
  Intellect 357 and Expertise 0.356 (9 × 357 × 1.356 = 4,357); @ 28.161 a first shield of 8,415 from a heal of 16,831; @
  31.933 5,048 left and 3,747 added give 4,353.
- Meticulous Runesmith's record has `IncreasedCriticalStrikeChance` 0.25, effect 2048's. No talent of the logs grants
  effect 2048 (game-data-authority).
- The Dragon's Embrace (1002854) comes at each Levitate, 0.10 of max health (game data, the perk's
  `Perk.MaxHealthBasedAbsorb.VigorMosse.MaxHealthPercentage` row, named by Vigour's entry `CharacterID.Hero.Vigor` of
  `GA_Perk_Passive_MaxHealthBasedAbsorb`'s "Hero To Data Map").
- The Dune's Grace (1002855, magic damage taken × 0.5) comes with Levitate, between her casts. Under the log's aura her magic
  hits read 1.000 of the log's damage after mitigation with the aura at the log's events, and 2.000 where the engine lacked
  it (`ProtectiveEnchantAuraLogTests`, with Sylvie's and Aeona's hits: 2 hits of each aura at another reading).

## Casts

- Casts a minute over the 24 slices: Dawnflare 9.62, Radiant Blast 8.60, Dawnbreaker Orb 7.57, Rune of Renewal 5.02,
  Soulbrand 4.80, Luminous Barrier 4.02, Twilight Skybolt 3.95, Circle of Light 3.52, Runic Proliferation 1.01,
  Levitate 0.70, Lightshaper's Ward 0.67, Avatar of Light 0.23.
- Every Vigour has the talents Grand Proliferation, Meticulous Runesmith, Ceremony of Light, Radiant Soul and Sacred
  Barrier. Under Runic Proliferation, Grand Proliferation's cast of a rune ability is instant on up to 4 targets at ×1.2 for
  2 runes (1cAfr4DvZKzMqV76 fight 10: 56 Soulbrands, 38 Runes of Renewal and 32 Luminous Barriers cast instantly; Rune of
  Renewal heals 4 members @ 25.355 and Soulbrand brands 4 enemies @ 28.363).
- A rune ability tapped is instant on one target. Held, it is the Grand Design: a begincast and the 1.2 s hasted cast, 2
  runes and ×0.6 on 1 to 4 targets. Outside Runic Proliferation each instant cast of the 26 Vigour slices has one target
  (519 Soulbrands, 929 Runes of Renewal, 311 Luminous Barriers). Fc8v6yWxD14GQMnV fight 19: a barrier absorbs 6,759 a
  target on a tap, 4,103 on a held cast of 3 targets and 3,994 of 1.
- Enlightened Soul extends Luminous Barrier: 76 of 223 barriers of D1fBhVPkwYKXWbpr fight 1 last over 12.1 s, and 9 of
  323 of qrdKLXWa4yR81gHk fight 2 (no Enlightened Soul).
- Expansive Mind is logged as 1001294 alone, never 1001292. Effect 1292 "Expansive Mind" has the modifier Spirit Additive
  0.2. Spirit Refunds per Mana-spending cast with it and without: X82J6bGRNBracxLg fight 7 0.506 and 0.194,
  YFXWfABdbaMRPV6Q fight 6 0.352 and 0.157. A ×1.2 of the hero's Spirit raises them by less than a fifth.
- Spirit of Heroism is effect 2277, the healers' (ability 1505's commit trigger with `Character.Role.Healer`): Vigour has
  1002277 at each Avatar of Light, 92 applications at the 92 casts of the 24 slices.
- Remove Magic: 293 casts over the 24 slices, each spending its Mana in the log (2NwV9b6jdhFnzXJk fight 2 @ 16.1 s: the
  log's Mana 84 under the engine's before it).
- Every Twilight Skybolt cast has target -1. A cast that heals has its heal in its own millisecond (X82J6bGRNBracxLg
  fight 7: 47 of 151 casts heal).
- Radiant Blast, Dawnbreaker Orb, Circle of Light, Luminous Barrier and Avatar of Light have cooldowns of base × (1 − CDR) /
  Haste at their start; Runic Proliferation's and Lightshaper's Ward's take CDR alone.

## Damage

- Soulbrand: Remnant (1002432) is 3 × 3.019 × Intellect on every application, the first included; the brand ticks (1001315)
  3.019 × Intellect every 3 s over Haste for 24 s with a partial last tick. The ticks crit (1cAfr4DvZKzMqV76 fight 10 @
  28.363: each application deals its Remnant at once, the first on an enemy among them).
- A Grand Design's brands are the enemies of the cast's Remnant hits in the log; free dice brands those enemies. With
  the first 4 enemies of the list and the engaged ones among them, YFXWfABdbaMRPV6Q fight 6 had a mean of 699 brand
  ticks over 10 free dice runs, of the log's 1,908: the same enemies were rebranded and the log's others went without.

## Unverified

- Divine Light (talent 650): no Vigour slice of the patch has the talent. Its buff is effect 3103 "Divine Light", up to 4
  stacks with no duration, each stack a free Circle of Light of twice the healing.
