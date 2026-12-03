# 0254. Each browser is a visitor with a persistent cookie

Status: Accepted

## Context

Each browser is a visitor with its own jobs, sims, reviews and action lists. A cookie without persistence lasts until
the browser closes, and the next visit is a new visitor with none of their saved builds, lists, sims or reviews. Cookies
issued before persistence end with the browser. No component reads the HTTP request. Blazor sets the authentication
state before it creates any component.

## Decision

- `VisitorIdentity.IssueAsync` gives a request without a visitor cookie a random visitor ID in a persistent HttpOnly
  cookie. Every tab of the browser shares the cookie.
- `VisitorIdentity.IssueAsync` sets the request's user too, so the page rendered for the same request has the visitor.
- `VisitorIdentity.IssueAsync` issues a cookie that ends with the browser again for the same visitor, with
  `IsPersistent` true.
- A circuit reads the visitor from its user (`AuthenticationStateProvider`).
- `VisitorIdentity.Of` is synchronous, because the authentication state is complete when a component's services
  resolve. It throws on an incomplete state.
- `ServiceApp.Build` persists the DataProtection keys in the data folder's `keys` directory, so a visitor keeps their ID
  when the app restarts.

## Code

- `src/FellowshipSim.Service/Services/VisitorIdentity.cs`: `VisitorIdentity.IssueAsync`, `VisitorIdentity.Of`,
  `VisitorIdentity.ConfigureCookie`
- `src/FellowshipSim.Service/ServiceApp.cs`: `ServiceApp.Build`
