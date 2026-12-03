# 0243. Sign-in is the authorization code flow with PKCE for SimFell's public client

Status: Accepted

## Context

A public client's ID is meant to be seen, so SimFell's public FellowshipLogs API client has no secret. FellowshipLogs
redirects to a registered address with a code.

## Decision

- `FellowshipLogsSignIn` uses the authorization code flow with PKCE. The user signs in on FellowshipLogs, and the code
  and the verifier give the user's token. The user's requests spend their own FellowshipLogs user points first.
- `FellowshipLogsSignIn.ClientId` (`01a184e8-f34e-721e-9067-1fe8884bc1ca`) has exactly three registered redirect
  addresses: `SiteRedirect` (`https://simfelldev.github.io/signin`), `LoopbackRedirect`
  (`http://127.0.0.1:47213/signin`) and `LocalSiteRedirect` (`http://127.0.0.1:5000/signin`).
- `BrowserSignInLauncher` sends the page to FellowshipLogs, which redirects back to `/signin` on the site, or on a local
  build to `LocalSiteRedirect`. The pending sign-in is in the tab's session storage under the key `simfell.signin`.

## Code

- `src/FellowshipSim.Logs/FellowshipLogsSignIn.cs`: `FellowshipLogsSignIn.ClientId`, `FellowshipLogsSignIn.SiteRedirect`,
  `FellowshipLogsSignIn.LoopbackRedirect`, `FellowshipLogsSignIn.LocalSiteRedirect`
- `src/FellowshipSim.Web/BrowserSignInLauncher.cs`: `BrowserSignInLauncher`
