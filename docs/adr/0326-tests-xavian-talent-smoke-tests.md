# 0326. Xavian talent smoke tests run one logged hero on one thread

Status: Accepted

## Context

- Every talent and legendary run uses the Xavian of the XyGpcHjNaAzgk7mW fight 20 replay (Urrak Markets), loaded from
  `Fixtures/xavian_character.json`.
- `MonteCarloSimulator` builds one hero from the factory. The test records that hero's events.
- Zenith Technique adds about 0.3 DPS of Shining Halo on 1 target. At 200 iterations the sims with and without it are
  within their spread (seeds 1 and 1001: −0.02 and +0.12). At 2,000 iterations the gap is 0.30 and 0.29 against a spread
  of 0.10 between the seeds.

## Decision

- `XavianTalentSmokeTests.Run` deserializes the fight 20 character and runs `MonteCarloSimulator` with
  `degreeOfParallelism: 1`.
- `XavianTalentSmokeTests.Talent_Is_Modeled_And_Takes_Effect` runs 200 iterations, and 2,000 for Zenith Technique.

## Code

- `tests/FellowshipSim.Tests/XavianTalentSmokeTests.cs`: `XavianTalentSmokeTests.Run`,
  `XavianTalentSmokeTests.Talent_Is_Modeled_And_Takes_Effect`
