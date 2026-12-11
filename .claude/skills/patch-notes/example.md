**SimFell v0.9.0: Gear comparison**

**New hero**
- Brannoc: tank, with a default action list

**Gear**
- New **Compare** tab: sims up to 10 sets of gear in one run, with a DPS bar for each
- Import a set from a FellowshipLogs fight or from your saved builds
- Tempers now count toward item level. Before, a fully tempered item had the stats of an untempered one.
- `gear_set=` profile lines, one for each set

**Sim results**
- **Damage by pull**: each pull's DPS, duration and enemy count
- The DPS timeline shows Spirit ability casts
- Hover an ability to see its crits, casts and damage per cast

**Replays**
- Reviews open about 2x faster (14 s → 6 s on a 40 minute run)
- The import list can be sorted by dungeon or date
- Replay accuracy for Brannoc: 97.2% of hits matched over 15 fights

**Action lists**
- `pull.remaining` and `pull.is_boss`
- `sync=<ability>` holds an ability for another's cooldown

**Heroes**
- Rime: updated default action list
- Tariq: Thunder Call's cooldown has the game's value (30s → 25s)

**Fixes**
- Sims with two copies of one relic no longer stop with an error
- Saved builds keep their order after a reload. Builds saved before this update need saving again

**General**
- Game data is from patch 0.5.1.0
- Performance fixes/updates

DPS results change for Rime and Tariq. Every other hero has the same results as before.

**Known issues**
- Brannoc takes 1.2x the logged damage in pattern sims
