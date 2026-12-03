# 0212. FellowshipLogs access in the app: developer credentials, a user's sign-in and the host's launcher

Status: Accepted

## Context

FellowshipLogs' terms keep an API client to its owner, so only developers set API credentials. A user signs in to
FellowshipLogs instead, and a signed-in user's requests spend their own FellowshipLogs points. The browser app leaves
the page for FellowshipLogs and comes back to `/signin`. The desktop and local apps open the browser and wait for it on
this computer. The hosted web app has no sign-in.

## Decision

- `LogsSettingsStore` reads the FellowshipLogs API credentials from the configuration keys `FELLOWSHIPLOGS_CLIENT_ID`
  and `FELLOWSHIPLOGS_CLIENT_SECRET`: the host's environment, the `simfell` user secrets, or in development the
  repository's git-ignored `settings.json`, which each app's build copies in. No page takes or saves them. A user signed
  in through `LogsSignIn` comes first, and their requests spend their own points.
- `LogsSignIn` stores the signed-in user's token in `signin.json` in the data folder (in the browser app, the browser's
  storage) and renews it from its refresh token as it expires. The host's `ISignInLauncher` runs the sign-in, and a host
  with no launcher has none (`CanSignIn`).
- `LogsSignIn.SignInAsync` in the browser app leaves the page for FellowshipLogs, and the sign-in completes on the way
  back through `LogsSignIn.CompleteAsync`.
- `ISignInLauncher` is a host's sign-in to FellowshipLogs. The browser app sends the page to FellowshipLogs, which sends
  it back to `/signin`. The desktop and local apps open the browser and catch the way back on this computer
  (`LoopbackSignInLauncher`).
- `ISignInLauncher.SignInAsync` returns the user's token when the sign-in completes in that call, and null when the page
  goes to FellowshipLogs and the sign-in completes on its return.
- `ISignInLauncher.TakePendingAsync` returns the sign-in the host started before it sent the page away, and takes it so
  it completes once. It returns null when there is none.
- `LoopbackSignInLauncher` opens FellowshipLogs in the browser, which sends it back to
  `FellowshipLogsSignIn.LoopbackRedirect`. The launcher listens there, on this computer alone, for the code. The page
  there tells the user they can close it.
- `SettingsCard` reports whether the app's own API client is set up and takes no client credentials.
  `AppPage.All` leaves out the Setup page, the card's one page, so no user sets a client. A user signs in through
  `LogsAccount` in the layout and `LogsSignInPrompt` on each import.
- `LogsSignInPrompt` shows where the app needs FellowshipLogs and has no access: a sign-in where the app can sign in,
  otherwise a note that the app downloads no fights. Nothing shows once the app has access.
- `LogsSignInPrompt.SignInAsync` in the browser app navigates away to FellowshipLogs. In the desktop and local apps it
  waits for the browser to come back.

## Code

- `src/FellowshipSim.UI/Services/LogsSettingsStore.cs`: `LogsSettingsStore`
- `src/FellowshipSim.UI/Services/LogsSignIn.cs`: `LogsSignIn`, `LogsSignIn.CanSignIn`, `LogsSignIn.SignInAsync`,
  `LogsSignIn.CompleteAsync`
- `src/FellowshipSim.UI/Services/ISignInLauncher.cs`: `ISignInLauncher.SignInAsync`, `ISignInLauncher.TakePendingAsync`
- `src/FellowshipSim.UI/Services/LoopbackSignInLauncher.cs`: `LoopbackSignInLauncher`
- `src/FellowshipSim.UI/Replay/SettingsCard.razor`: `SettingsCard`
- `src/FellowshipSim.UI/Shell/AppPage.cs`: `AppPage.All`, `AppPage.Setup`
- `src/FellowshipSim.UI/Replay/LogsSignInPrompt.razor`: `LogsSignInPrompt`, `LogsSignInPrompt.SignInAsync`
