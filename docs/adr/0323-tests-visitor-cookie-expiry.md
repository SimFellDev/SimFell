# 0323. The visitor cookie has an expiry past 399 days

Status: Accepted

## Context

A cookie without an expiry ends with the browser. The next visit is then a new visitor, without the saves of the visitor
before.

## Decision

`VisitorIdentity.ConfigureCookie` gives the visitor cookie an expiry of 400 days with sliding expiration.
`VisitorCookieTests` checks that a new visitor's cookie has an `expires` more than 399 days ahead.

## Code

- `src/FellowshipSim.Service/Services/VisitorIdentity.cs`: `VisitorIdentity.ConfigureCookie`
- `tests/FellowshipSim.Tests/Services/VisitorCookieTests.cs`: `VisitorCookieTests`
