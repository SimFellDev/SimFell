# 0241. The engine server takes fights of any size and RemoteSimEngine waits for long work

Status: Accepted

## Context

A raw fight is the body of a review request, and one fight's events can exceed 60 MB. Whole-fight files in
`data/fights` reach 99 MB, near the form's default limit of 128 MB. A review of a long fight takes minutes, and a sim can
run for hours. Fights report progress on their own threads. A fight download and a replay run longer than the resilience
handler's timeout, and neither is repeated on failure.

## Decision

- `EngineApp.Build` sets `ApplicationName` to the FellowshipSim.EngineServer assembly name, so the mapped controllers are
  this assembly's, also when another program hosts the engine app.
- `EngineApp.Build` sets Kestrel's `MaxRequestBodySize` to null.
- `ReplayController.Import` sets `MultipartBodyLengthLimit` to `long.MaxValue`, as the review endpoint has no body limit.
- `SimController.Simulate` reports progress through a bounded channel of capacity 1 with `DropOldest`. The channel keeps
  the latest report, and the request's thread writes it.
- `RemoteSimEngine` reaches the engine server at the service name `engine` (service discovery,
  `services:engine:http:0` in configuration) unless its client already has a base address. Each request has the shared
  `EngineKey` as bearer token. A 400 reply throws `SimEngineException` with the server's error. Any other failure throws
  `HttpRequestException`.
- `RemoteSimEngine.RequestTimeout` is 10 minutes, the longest wait for a reply to any request but a sim. A sim runs until
  its result or until its caller cancels it.
- The `HttpClient` of `RemoteSimEngine` has `Timeout.InfiniteTimeSpan`.
- `RemoteSimEngine.ReviewAsync` sends the raw fight as the request body. The reviews endpoint reports no progress, so the
  progress parameter receives nothing.
- `RemoteSimEngine.SimulateAsync` reads the sims stream one `SimStreamLine` at a time. Cancelling the token closes the
  connection, and the server stops the sim. A read broken by the closed connection becomes `OperationCanceledException`,
  because it is no failure of the sim.
- `RemoteSimEngine.SendAsync` leaves its `HttpRequestMessage` undisposed. Disposing the message disposes a review's
  fight stream, and the caller owns that stream.
- `Extensions.AddServiceDefaults` adds no resilience handler to the HTTP client defaults.

## Code

- `src/FellowshipSim.EngineServer/EngineApp.cs`: `EngineApp.Build`
- `src/FellowshipSim.EngineServer/Controllers/ReplayController.cs`: `ReplayController.Import`
- `src/FellowshipSim.EngineServer/Controllers/SimController.cs`: `SimController.Simulate`
- `src/FellowshipSim.Service/Services/RemoteSimEngine.cs`: `RemoteSimEngine.RequestTimeout`, `RemoteSimEngine.ReviewAsync`,
  `RemoteSimEngine.SimulateAsync`, `RemoteSimEngine.SendAsync`
- `src/FellowshipSim.Service/ServiceApp.cs`: `ServiceApp.Build`
- `src/FellowshipSim.ServiceDefaults/Extensions.cs`: `Extensions.AddServiceDefaults`
