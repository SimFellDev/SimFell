# 0392. The Reports workflow sims each folder of profiles/ for the site

Status: Accepted

## Context

- A report of `profiles/<patch>/` has the numbers of the engine that simmed it (ADR 0386).
- `tools/write-reports.sh <patch>` sims every file of the folder with 5,000 iterations and 4 threads, once for the page
  and once for the record.
- A GitHub-hosted Linux runner has 4 cores.
- The CLI's HTML format comes from FellowshipSim.Reports, and its build runs `client/`'s npm build, so the build needs
  Node.js.

## Decision

- **Reports.** `reports/` is git-ignored. `tools/write-reports.sh <patch>` writes `reports/<patch>.html` and
  `reports/<patch>.json`, so a report on the site has the numbers of `main`'s engine and profiles.
- **Workflow.** The Reports workflow runs on a push to `main` with a change to `profiles/`, to a project the CLI builds
  (FellowshipSim.Cli, Engine, Core, its generators, Logs and Reports, and `src/Directory.*.props`), to
  `tools/write-reports.sh`, to `tools/reports-index.cs` or to the workflow's file, and from Actions > Reports > Run
  workflow. Its build job sets up Node.js 24 and .NET 10, runs `tools/write-reports.sh` for each folder of `profiles/`,
  runs `tools/reports-index.cs` and deploys the site. The job uploads `reports/` as the `reports` artifact for 30 days.
- **Site tool.** `tools/reports-index.cs` reads the files of `reports/`: a `.json` record and an `.html` page for each
  report and no other file or folder. Each report is named after a folder of `profiles/` and has a row for each file of
  that folder.

## Code

- `.github/workflows/reports.yml`
- `tools/write-reports.sh`
- `tools/reports-index.cs`
- `.gitignore`: `/reports/`
