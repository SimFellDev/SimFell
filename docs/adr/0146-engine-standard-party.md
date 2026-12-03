# 0146. The standard party is the most common hero of each role in the whole-fight files

Status: Accepted

## Context

A sim with `incoming_damage=true` and no `party_member` line has the game's standard party: one tank, one healer and two
DPS heroes, with the simulated hero in the place of its role. Each hero of it is the most common hero of its role in the
56 whole-fight files in `data/fights`:

- Tank: Helena in 20 files, as many as Xavian and more than Meiko's 16.
- Healer: Vigour in 26 files, the most of the healers (Sylvie 21, Aeona 9).
- First DPS: Elarion in 25 files, the most of the DPS heroes.
- Second DPS: Mara in 21 files, the second most of the DPS heroes (Ardeos 20).

## Decision

- `StandardParty.Tank` is Helena, `StandardParty.Healer` is Vigour, `StandardParty.FirstDps` is Elarion and
  `StandardParty.SecondDps` is Mara.
- `StandardParty.HeroOf` is the default hero of a `party_member` line with a role and no `hero` key.

## Code

- `src/FellowshipSim.Engine/StandardParty.cs`: `StandardParty.Tank`, `StandardParty.Healer`, `StandardParty.FirstDps`,
  `StandardParty.SecondDps`, `StandardParty.HeroOf`
