# 0244. Every host running fights in-process sets the engine server's runtime options

Status: Accepted

## Context

A fight's rarely run code keeps compiling new methods, and each compilation postpones the tier-up of the fight loop.
2,000 fights took 6 s on one core, against 2.4 s with `System.Runtime.TieredCompilation.CallCountingDelayMs` at 0.
.NET for Mac Catalyst has no server GC and refuses the property.

## Decision

- `FellowshipSim.EngineServer.csproj`, `FellowshipSim.Cli.csproj` and `FellowshipSim.Desktop.csproj` set
  `System.Runtime.TieredCompilation.CallCountingDelayMs` to 0, so hot methods move to tier 1 without the call-counting
  delay.
- `FellowshipSim.Service.csproj` sets the same option, because the one-person app (Local) runs fights in its own process.
- `FellowshipSim.Desktop.csproj` sets `ServerGarbageCollection=true` and `ConcurrentGarbageCollection=false` for the
  Windows target alone.

## Code

- `src/FellowshipSim.EngineServer/FellowshipSim.EngineServer.csproj`
- `src/FellowshipSim.Cli/FellowshipSim.Cli.csproj`
- `src/FellowshipSim.Desktop/FellowshipSim.Desktop.csproj`
- `src/FellowshipSim.Service/FellowshipSim.Service.csproj`
