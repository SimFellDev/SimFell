# 0418. A signed-in user's sims are saved to S3 and open for anyone with the link

Status: Accepted

## Context

- The browser app is a static site, and its saved sims are in one browser's storage (ADR 0237).
- `SimJob.Id` is a random 128-bit ID the browser creates as it queues a sim, and `SavedSim.Id` is the same ID.
- A FellowshipLogs access token from SimFell's sign-in (ADR 0243) is a JWT. Its `aud` is SimFell's client ID and its `sub`
  is the user's ID. The user API answers `currentUser { id }` with the same ID at every sign-in, and refuses a token with
  an altered signature.
- The token is valid for 360 days and has the `view-user-profile` and `view-private-reports` scopes.
- A sim's `SimResult` at 1,000 iterations is 255 KB to 945 KB of JSON, and 57 KB to 172 KB gzipped.
- A Lambda function takes a 6 MB request, and API Gateway sends it a gzipped body as base64, a third larger.
- AWS Budgets updates up to three times a day, 8 to 12 hours apart, so a budget's notification follows its cost by hours.
- CloudWatch has the API's request count within minutes.
- GitHub's OIDC token for a workflow on `main` names the repository and the branch in its subject claim.
- The first 1,000 CloudFront invalidation paths each month are free, and each path after them has a charge.

## Decision

- **Saving.** Every sim a signed-in user starts in the browser app is saved online when it finishes, at
  `/report/{id}` with `SavedSim.Id` as the ID. A sim started while signed out stays in that browser.
- **Access.** Anyone with a report's address can open it, with its profile name, build and action list.
- **Stack.** `deploy/aws/simfell-reports.yaml` is the whole service: an HTTP API with one Lambda function to save, list,
  edit and delete, a private S3 bucket for the reports, a DynamoDB table for each user's list, and a CloudFront
  distribution to read reports.
- **Region.** Both stacks are in `us-east-2` (Ohio), since most Fellowship players are in the US. CloudFront serves reports
  from its locations worldwide.
- **Functions.** `FellowshipSim.ReportsService` is one Native AOT program for both functions, on Lambda's
  `provided.al2023` runtime, and a function's handler setting names its part. Native code has no JIT compilation at a cold
  start, and a service with few requests has many cold starts. `tools/build-reports-service.sh` builds it in AWS's Amazon
  Linux 2023 image, since a native program needs the system libraries of its runtime. A trimming warning fails the build.
- **Shared types.** `FellowshipSim.ReportContracts` has the list, its rows, an edit and the limits, for the app and the
  function. The function keeps a row's summary as JSON, so a new summary field needs no deploy of the service.
- **User.** The function sends the token to FellowshipLogs' user API and takes the user's ID from the answer. It accepts
  tokens with SimFell's client ID as `aud`. The token is in no log line and no stored object. The user's ID is in the
  function's logs and the table's key, and in no report.
- **Reports.** The object `reports/{id}.json` is the report, gzipped: `schema`, `engineVersion`, `summary` and `sim`.
- **Rows.** The table has a row for each report, with `userId` as its partition key and `reportId` as its sort key. A row is
  the function's record of a report's owner, and has its title, favourite, summary and time of save. Each save, edit and
  delete writes its own row, so saves at once are independent.
- **Order of a save.** The row is written before the report, so a report always has an owner and a retry after a failed
  write completes the save. A report is written with `If-None-Match: *`, so a save never replaces a report.
- **App.** `OnlineReports` sends a finished sim after the browser has its own copy, and a sim whose upload fails stays in
  the browser, and its page has a Save online button. A save has three tries. `/report/{id}` looks in the job queue, the
  browser's sims and then CloudFront, and `/jobs/{id}` is a replay's page and leads to `/report/{id}` for any other ID. A
  run comparison's file has its first run's result once, in `Runs`.
- **List.** Sim results has the user's online sims and the browser's, each once, with the online title and favourite. A
  delete there deletes both copies, and the browser's own limit of 20 sims deletes its copy alone.
- **Place.** Each sim in Sim results and at the top of its report has a cloud icon for a sim online and a computer icon
  for a sim in this browser alone. The place comes from the user's list, or from CloudFront for a signed-out user. A place
  the service did not answer for has no icon.
- **Addresses.** The Release workflow reads the service's addresses from the stack and gives them to the browser app's
  build. A build without them saves no sims online.
- **Edits.** A new title or a favourite changes the row alone, so the report's 90 days keep their start. The report's
  page has the title from the save.
- **Retention.** S3 deletes a report 90 days after its save. The table deletes its row by `expiresAt` within days of that
  time, and the list has no row older than 90 days. A user keeps 100 reports and up to 50 favourites on top of
  them, and a save past the 100 deletes the oldest. A favourite has the same 90 days.
- **Missing reports.** CloudFront has no permission to list the bucket, so S3 answers 403 for a report it does not have.
  The app reads 403 and 404 as an expired or deleted report.
- **Cache.** CloudFront and the browser each keep a report for 5 minutes, so a deleted report closes soon after with no
  invalidation charge.
- **Limits.** A report is at most 4 MB gzipped and 32 MB unpacked. The API takes 10 requests a second and a burst of
  20, every caller together.
- **Budget.** At 2.50 USD in a month the account's budget sends an email. At 5 USD it sends another and the switch
  function turns off the API and the CloudFront distribution. The function turns both on again on the first of the
  month. The address of the emails is a parameter in the AWS account, from `simfell-github.yaml`.
- **Flood.** Over 10,000 requests in an hour, the switch function closes the API and leaves reports open. Every 6 hours
  it opens the API if the alarm has cleared. The alarm acts in the hours before the budget has a flood's cost.
- **Deployment.** The Reports service workflow builds the functions on an Arm runner, uploads them to the build bucket of
  `deploy/aws/simfell-github.yaml` and deploys the stack, on a push to `main` with a change to either, and its
  `resume` input turns the service on at any time. The workflow assumes the role of `deploy/aws/simfell-github.yaml`
  through OIDC, so GitHub has no AWS key. Every role the reports stack creates has that template's permissions boundary,
  so the workflow cannot give itself more access. An administrator applies `simfell-github.yaml`.

## Code

- `deploy/aws/simfell-reports.yaml`
- `deploy/aws/simfell-github.yaml`
- `deploy/aws/README.md`
- `.github/workflows/reports-service.yml`
- `deploy/aws/reports-service.Dockerfile`
- `tools/build-reports-service.sh`
- `src/FellowshipSim.ReportsService/`: `ReportsFunction`, `ReportLibrary`, `DynamoReportIndex`, `S3ReportStore`,
  `SwitchFunction`
- `src/FellowshipSim.ReportContracts/`: `OnlineReport`, `OnlineReportList`, `OnlineReportEdit`
- `tests/FellowshipSim.Tests/ReportsService/`
- `src/FellowshipSim.UI/Services/OnlineReports.cs`: `OnlineReports`
- `src/FellowshipSim.UI/Services/OnlineReportFile.cs`: `OnlineReportFile`
- `src/FellowshipSim.UI/Services/SavedSimList.cs`: `SavedSimList`
- `src/FellowshipSim.UI/Pages/SimReport.razor`: `SimReport`
- `src/FellowshipSim.UI/Jobs/SavedPlace.razor`: `SavedPlace`
- `src/FellowshipSim.Web/BuildMetadata.cs`: `BuildMetadata`
- `.github/workflows/release.yml`: the web app job
- `.github/workflows/tests.yml`: the Reports service, native build job
