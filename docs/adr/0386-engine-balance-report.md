# 0386. The balance report sims each hero's built-in profile on the Default dungeon, and a static page shows it

Status: Accepted

## Context

- The Release workflow's web app job publishes a static site, and its runner has no `data/` folder.
- One hero's `Default` dungeon sim at 1,000 iterations and 4 threads took about 2 s on the development machine (Elarion
  2.1 s, Helena 1.9 s, Sylvie 2.3 s), about 25 s for the 12 heroes.
- A tank's or a healer's HPS and DTPS come from incoming damage, which a sim has only with `incoming_damage=true`.

## Decision

- **Builds.** Each hero has a balance profile, `Heroes/<Hero>/Profiles/Balance.simc`, an embedded resource beside the
  hero's `ActionLists` (`BalanceProfiles`). A balance report runs from the repository alone, since the Release workflow's
  runner has no `data/` folder. `simfell balance --profile <Hero>=<file>` replaces one hero's profile for a run, so a
  build under discussion is measured against the other heroes' built-in profiles.
- **Surface.** `simfell balance` writes the report as text, JSON or a static HTML page. The site is a static site
  published by the Release workflow's web app job, so a page written at release time needs no server.
- **Fight.** Every hero sims the built-in `Default` dungeon (`DefaultDungeons.Default`), so the bars of two heroes
  compare. A hero with role tank or healer sims with `incoming_damage=true`, and that setting alone gives the standard
  party (`StandardParty`) and the default damage pattern (`DamagePatternDefaults`).
- **Bars.** One sim of each hero gives every bar of that hero: DPS (`SimResult.MeanDps`) for every hero, HPS (`MeanHps`)
  for tanks and healers, DTPS (`MeanDtps`) for tanks. A tank's DPS, HPS and DTPS are of the same fights.
- **Iterations.** The CLI's default is 1,000 iterations, and the Release workflow runs 5,000 with 4 threads.

## Code

- `src/FellowshipSim.Core/Import/BalanceProfiles.cs`: `BalanceProfiles`
- `src/FellowshipSim.Engine/Balance/BalancePlan.cs`: `BalancePlan.For`, `BalancePlan.SimProfileOf`
- `src/FellowshipSim.Engine/Balance/BalanceRun.cs`: `BalanceRun.RunAsync`
- `src/FellowshipSim.Engine/Balance/BalanceReportWriter.cs`: `BalanceReportWriter.Write`
- `src/FellowshipSim.Cli/BalanceCommand.cs`: `BalanceCommand`
- `.github/workflows/release.yml`: the web app job's Write the balance report step
