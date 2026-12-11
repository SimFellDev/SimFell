# Ardeos: what the logs showed

These are Ardeos's mechanics as the combat logs show them, in the places the tooltips leave open.

The logs are 5 Ardeos fights (yMAZVJL9hTpFjqbC fight 7 on 2026-09-05; 1p7AXmHfwV9CYMxR fight 30, dBgbn8wD1RxL7Kma
fight 9, Fc8v6yWxD14GQMnV fight 19 and YC861NTRgLbmw4Qa fight 31 on 2026-10-22/23). Each point names its fights.

## Damage over time

- **Tick rate:** Searing Blaze, Engulfing Flames and Incinerate tick faster with haste. Fire Ball's and Fire Frogs'
  effects tick every 2s and 3s at any haste. Wildfire makes every effect tick 1.3 times as fast, and the ticks re-time
  the moment the rate changes (fight 7).
- **Fire Ball and Fire Frogs effects:** a new hit adds its share to the effect: the ticks left times their damage, plus
  the new share, over the full duration's base ticks (6 and 4). The ticks keep their timing (fight 7: Fire Ball on 19.4 @
  73.66s gives (50.5 + 473) / 6 = 87 a tick, as logged). The ticks left count at the base rate. In Wildfire, Fire Frogs
  ticks fit that count within 12%, and a count at Wildfire's rate would multiply the damage with every frog. Their ticks
  cannot critically strike (tooltips of effects 2293 and 1826).
- **Incinerate's extension** (1.5s a hit) never leaves an effect more than its full duration (fight 7: Fire Ball on 19.4
  after 8 hits @ 42.08-47.45s).
- **Incinerate's channel:** its first hits come one server frame after the channel starts (fight 7).
- **Slow Burn:** 0.5s per Fire Ball tick at any tick rate, a partial tick included (fight 7: an Engulfing Flames of 12s on
  25.1 lasts 15.5s through 7 Fire Ball ticks @ 25.88-41.38s, some in Wildfire). An extension never leaves an effect more
  than its full duration. The tooltip's text misleads; the effect is "Each tick of Fireball extends the duration of
  Searing Blaze and Engulfing Flames by 0.5s" (per the user).
- **Incinerate's stacks:** a tick at 8 stacks is 3.1 times one at 1 stack: stack n deals 1 + 0.3 (n - 1) times the base
  (fight 7). Effect 1829 has maxStacks 50 in the game data.
- **Cinders:** a tick's Cinders are the nominal ones divided by (1 + haste) (the in-game formula), so haste leaves the
  Cinders per second alone, and Wildfire's faster ticks keep their full Cinders (an Engulfing Flames under Wildfire gives
  more than 30). Fight 7 logged Engulfing Flames ticks of 3.85 Cinders, and 2.94 in Wildfire (3.85 / 1.3): that fits a
  division by Wildfire's rate too, which the engine no longer does; to check against the logs. Fire Ball ticks generate 2 times the
  falloff of the Fire Ball that applied them (deltas of 1.17-1.43). The tooltip gives this a 50% chance, but replays
  of all 5 fights refuse the fewest Detonates for want of Cinders when every tick generates.

## Detonate

- The cast is instant. Each enemy with an effect takes 3 hits, about 0.3s apart, and each hit is the damage its effects
  deal per second at the cast. Hits that land later keep that amount (fight 7 on 29.2 @ 220.6-225.1s: the hits include
  an Incinerate effect that had ended). The hits crit on their own, and the effects keep ticking.
- The hits take no multiplier of their own: the effects' damage already has every damage bonus. The logged Detonate
  damage over the replay's is 0.98-1.07 of the same ratio for the effects it detonates (five fights, mean 1.03).
- Detonate's global cooldown is not hasted: 31 server frames (1.033s), or 29 (0.967s) when a legendary item is worn (its +10%
  cooldown recovery; in game). Across the five fights, 896 Detonates in a row come 0.96-0.97s apart at every haste from 0.2 to 1.3. The other instants take the hero's 1.5s global cooldown, hasted.
- On many enemies the server sends the hits one frame at a time, so they queue up and land up to several seconds late
  (fight 7: 89 hits in the 5.1s after the last cast of a pull).

## Fire Ball, Infernal Wave, Apocalypse

- Fire Ball strikes 0.95-1.0s after the cast (fight 7, 40 casts). Infernal Wave lands 0.05-0.65s after it.
  Apocalypse lands as its cast completes.

## Fire Frogs

- A cast's frogs make their first attacks 1.7-2.6s after it. A lone frog attacks every 20 server frames (fight 7, final
  boss 32.1 @ 683.0s: 5.64, 6.31, 6.98 and 7.65s after the cast).
- On the fight 7 final boss, the only enemy @ 570-715s, the replay makes 257 frog attacks against the log's 268, at 0.96
  of the logged damage. Its Fire Frogs effect matches 51 of the 52 ticks, at 0.95 of the logged damage.
- Frog Squad's 20% applies to the effect as well as to the hits. Without it the effect deals 0.81-0.83 of the logged
  damage in the three fights with the talent (fights 7, 19 and 31); with it, 0.97-1.00.
- On many enemies the engine's frogs pick other enemies and times than the logged frogs, so the effect on each enemy
  holds a different share of the hits. The replay's totals stay within 0.97-1.14 of the log.
- A Pyrophibian Frenzy frog makes its first attack 1.2-1.3s after the tick that spawned it. That delay comes twice as
  often as any other among 92 frogs attacking alone (fights 7 and 19).

## Legendaries

- Item 5898 is Explosivo for Ardeos (fights 30 and 9 show Apocalypse: Explosivo damage, effect 3175, ticking every 3s).
- Item 5900 is Devouring Flame for Ardeos. In fights 19 and 31, the logged Engulfing
  Flames damage is 1.05 and 1.16 of the replay's with Devouring Flame modeled, and 1.30 and 1.53 without it.
- Item 5899 is Fire Toad for Ardeos (GWChJ8P7tn6fHgV3 fights 14-18, 453 explosions). A toad's explosion is logged as a
  Fire Frogs hit (effect 1827): 8.5 times a frog's hit on the main target, and 500% times sqrt(1/N) on the others, N the
  enemies it hits with the main target (2: 3.4 times a frog's hit, 6: 1.9, 12: 1.3). It leaves the Fire Frogs effect, as
  a frog's hit does. Every Fire Frogs cast has at least one, 1.5-5.4s after it. Modeled, the replay matches 18-61 more
  logged hits a fight; the 20% roll has no proof in the log (a toad is a Fire Frogs hit), so the replay takes none. A
  toad explodes once, on its target and on every enemy near it, with no leap from enemy to enemy (per the user).

## Burning Initiative (fight 7)

- The first resource value is the Burning Embers' Cinders, at the first cast.
- A fight starts with 2 Burning Embers (200 Cinders, hero attribute Resources). Three current-patch fights have 200
  Cinders at the first event (H3bazpTR4G9MPFxy fight 5, NgLfp9JQkYVd2mGT fight 7, TPBcMLj1CNthzxk2 fight 6). A pull's start
  leaves the Cinders alone. All 98 Ardeos players in the logs of build 27271866 start at 200.
- A respawn or battle revive sets the Cinders to 200, with no second Burning Initiative grant (H3bazpTR4G9MPFxy fight 5
  for the 200 after a death).

## Talents in fights 30 and 9

- **Cascading Inferno:** each Detonate adds a stack, and each instant Infernal Wave takes 4 (7 to 3, 8 to 4).
- **Reign of Fire:** 35 and 12 buffs, against 30.5 and 13.4 at 1.5 PPM over the Detonates cast.
- **Great Balls of Fire:** replays deal 1.02 and 1.08 of the logged Fire Ball hits, and 1.04 and 1.13 of the logged
  effect. Without the extra 10%, the effect would deal 0.69 and 0.75.

## Spontaneous Combustion (fights 19 and 31)

- A tick it empowers is a grievous crit. 10.9% and 10.8% of the Searing Blaze and Engulfing Flames ticks are grievous,
  with crit ratings of 106 and 153. The model uses 10% with no crit term.
- A replay proves only part of the procs (308 and 158 of 474 and 271 expected on Engulfing Flames): the engine's ticks
  drift from the log's by more than the 0.35s the proof allows.

## Unverified

A fight starts with 4 Burning Embers with Burning Initiative (its 2 additional, from the talent's text).

Backdraft, Flare Up, Agonizing Blaze, Firestarter, Crash and Burn, Crackling Inferno and Intensifying Inferno use their
tooltips and the game data. No log has confirmed them, Cascading Inferno's crit, or Cinders and Reign of Fire's Fire
Ball charge.

- Combat logs report Cinders as resource type 2, in hundredths.
- Searing Blaze generates 15 Cinders over its 30s, the same each tick; the tooltip's Cinder total is outdated. A recast
  keeps up to 30% of the duration from the time left (per the user), and an extension brings it up to that refreshed
  duration at most.
- A Searing Blaze recast keeps the ticks on the first cast's rhythm, every 2s shortened by haste. The game changed this
  behaviour, and a new effect can reset the ticks.
- Engulfing Flames generates 30 Cinders over its 9s, the same each tick, so Undying Flame's longer duration adds ticks of
  the same Cinders. Its charges recharge with cooldown recovery and not with haste (tooltip).
- Fire Ball's charges recharge 1 + haste times as fast: the tooltip applies Haste as Cooldown Acceleration on Fire Ball.
  Fire Ball strikes the enemies present at its impact.
- Incinerate's damage (effect 1830) falls off with the target count (game data targetCountFalloff).
- Burning Initiative gives no Spirit Points. The game data has AdditionalSpiritPoints 50, and per the user those 50 Spirit
  Points were cut from the game.
- Firestarter's and Spontaneous Combustion's crit chance leaves Detonate's hits unchanged: Detonate reads the effects'
  damage before crit.
- Checked in game by the user, with Slow Burn: a Fire Ball cast 0.25s after an Engulfing Flames cast ends gives it 4
  extensions, 11s; a Fire Ball, an Engulfing Flames, then Wildfire give it 7 extensions, 12.5s (the 6 full Fire Ball ticks
  after the first and the last partial tick).
- Checked in game by the user: Wildfire during a Fire Ball's burn gives 8 ticks, the last about 0.35 of the first, with
  Wildfire cast right after the Fire Ball or a second later.
