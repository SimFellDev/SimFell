# 0144. The engine server streams a sim as NDJSON lines ending in one SimResult

Status: Accepted

## Context

FellowshipSim.EngineServer is `LocalSimEngine` over HTTP. A sim's page shows live progress while the sim runs, and a saved
`SimResult` stays readable after later versions add members.

## Decision

- `SimRequest` is the body of the engine server's `POST sims`: the profile to simulate and the sim's fights.
- `SimStreamLine` is one line of the `POST sims` response, sent as NDJSON with content type `application/x-ndjson`. Each
  line has one member: any number of `{"progress":{"completedFights":120,"fights":10000}}` lines, then one
  `{"result":{...}}` or `{"error":"..."}` as the last line.
- `SimResult` has a Monte Carlo sim's DPS statistics, per-ability DPS, damage over time, damage source counts, buff and
  debuff uptimes, one typical fight's casts and hits in order, Spirit Points, boss and all-enemy DPS, party DPS and the
  hero's share, fights by DPS and the target error.
- `SimResult`'s damage taken, healing, absorbs, deaths, health, the party's damage taken and deaths, and the typical
  fight's hits taken, heals and deaths have `MonteCarloResult`'s member names, and each is null for a sim with none.
- A tank's sim with incoming damage has external healing required, its share of max health, their standard deviations,
  timeline and interval; each is null in every other sim.
- `SimResult.HeroSeries` (healing, damage taken, mitigated damage and self healing at each second) and
  `SimResult.HpsDistribution` are null for a sim with no hit taken, heal or absorb, and for a result saved before they
  were recorded.
- `SimResult.TypicalFight` is the typical fight's index in the sim. Its seed is the sim's first seed plus the index.

## Code

- `src/FellowshipSim.Engine/SimRequest.cs`: `SimRequest`
- `src/FellowshipSim.Engine/SimStreamLine.cs`: `SimStreamLine`, `SimStreamLine.ContentType`
- `src/FellowshipSim.Engine/SimResult.cs`: `SimResult`, `SimResult.HeroSeries`, `SimResult.HpsDistribution`,
  `SimResult.TypicalFight`
