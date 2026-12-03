# 0281. Log-check tests measure the engine against the fights in data/fights

Status: Accepted

## Context

- Commit 080bdfb has the JsonNode builder of replay scripts.
- Combat logs: in every player of every whole-fight file, the logged combatantinfo `armor` is at least the gear's Armor
  attributes plus Stoic's Teachings' Armor at the player's Diamond power (`Diamond.StoicsTeachingsArmorAt`). In the players
  with no other Armor term it is that sum exactly.
- Combat logs, Unyielding Bloom's absorb (log ID 1002172). A first absorb on a player is one where the player's last 1002172
  event of that Sylvie is an earlier `removebuff`, or none. At a Heart Bloom pulse with overhealing on that player, the
  absorb is 0.5 x the pulse's overhealing x (1 + Expertise) x OutgoingAbsorptionMultiplier, each of the replayed Sylvie at
  the pulse.
  - The 26 Sylvie slices of patch 0.5.1.0: 3,558 of 3,593 first absorbs are within 1%, and none is within 1% of 0.5 x the
    overhealing.
  - The earlier slices: 3,067 of 3,102 were within 1%. Of the 35 others, 11 are a few points apart on an absorb under 100;
    2 are 0.98 to 0.99 of it; 7 are 1.11 to 1.13 of it (GbPp3nTCNVyrzxhK fight 26 at 539.384 s, v8rhNxVc3PwDqzBA fight 4
    at 11.656 s); 7 are 1.01 to 1.03 of it (T2qLPpmMkrAtJ9B1 fight 18 at 236.900 s); 8 are 0.36 to 0.88 of it
    (kYCNMwGW6cRKngr2 fight 2 at 1038.107 s).

## Decision

- `ReplayScriptBaselineTests` compares the replay script of every downloaded player's fight with
  `data/script-baseline/scripts.tsv`, scripts built at commit 080bdfb. Each line has the report code, fight ID and player ID,
  then the script's UTF-8 length and SHA-256, or `error` with the exception's type and message.
- `StoicsTeachingsLogTests` checks the logged armor against the gear's Armor plus Stoic's Teachings' Armor. The build's
  `Armor` is the logged total, so a bound Stoic's Teachings adds none.
- `UnyieldingBloomLogTests` checks each first absorb at a pulse with overhealing against 0.5 x the overhealing x
  (1 + Expertise) x OutgoingAbsorptionMultiplier. A first absorb at the cap 10 x Intellect x (1 + Expertise) x
  (1 + Expertise) is out of the count.
- Each of these tests does nothing without fights in `data/fights`; `ReplayScriptBaselineTests` also does nothing without
  `scripts.tsv`.

## Code

- `tests/FellowshipSim.Tests/ReplayScriptBaselineTests.cs`: `ReplayScriptBaselineTests.Every_Players_Script_Equals_The_Baseline`
- `tests/FellowshipSim.Tests/StoicsTeachingsLogTests.cs`:
  `StoicsTeachingsLogTests.The_Logged_Armor_Has_The_Gears_Armor_And_Stoics_Teachings`
- `tests/FellowshipSim.Tests/UnyieldingBloomLogTests.cs`:
  `UnyieldingBloomLogTests.A_First_Absorb_Is_Half_The_Overhealing_Times_One_Plus_Expertise`
