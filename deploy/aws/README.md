# Reports service on AWS

`simfell-reports.yaml` is the CloudFormation stack for saved sim reports (ADR 0418). The **Reports service** workflow
(`.github/workflows/reports-service.yml`) builds its functions from `src/FellowshipSim.ReportsService` and deploys it on a
push to `main` with a change to either.

## Give the workflow access

`simfell-github.yaml` is the role the workflow assumes and the bucket of its builds. An administrator of the SimFell account applies it once, and
again after a change to it:

1. In the CloudFormation console, in Asia Pacific (Sydney), create the stack `simfell-github` from
   `simfell-github.yaml`. If the account has a `token.actions.githubusercontent.com` identity provider, enter its ARN in
   `OidcProviderArn`.
2. In the SimFellDev organization's Actions secrets, add these for the `SimFell` repository:

   | Secret | Value |
   |---|---|
   | `AWS_DEPLOY_ROLE_ARN` | The stack's `RoleArn` output |
   | `AWS_BUDGET_EMAIL` | The address for the budget's emails |

3. Run the **Reports service** workflow on `main`.

## Off switch

| Cause | Off | On again |
|---|---|---|
| 5 USD in a month | Saving and viewing | The first of the next month |
| 10,000 requests in an hour | Saving | A check every 6 hours, once the last hour has fewer |

To switch both on sooner, run the workflow with **resume** selected. AWS sends a budget's notification once a month, so
after a resume the request alarm is the switch for the rest of that month.

## Tests

`dotnet test tests/FellowshipSim.Tests -c Release --filter "FullyQualifiedName~ReportsService"` runs the functions against
AWS and FellowshipLogs in memory.

## Native build

`tools/build-reports-service.sh` builds both functions with Docker into `artifacts/reports-service/function.zip`. Its
argument is `arm64` (AWS) or `x86_64` (a local AWS emulator on an x64 computer, with the stack's `Architecture` parameter
`x86_64`).
