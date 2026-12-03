# 0223. The Sim page's run settings: target error, seed, threads, dungeon and boss

Status: Accepted

## Context

A sim with a target error ends at a margin of error, and SimulationCraft gives such a sim a larger most-fights count. A
browser's .NET sees one processor. Ruby's Blessing of the Conqueror counts against bosses alone.

## Decision

- `SimPageState.TargetError` is the margin of error of the mean DPS at 95% confidence, in percent of the mean, at which
  a sim ends. 0 is a sim of every iteration. With a target error, `Iterations` is the most fights.
- `SimPageState.SetTargetError`: a sim at the default iterations that gains a target error gets
  `SimProfile.DefaultTargetErrorIterations` as its most fights, as SimulationCraft's does. A sim that loses its target
  error returns to the default iterations.
- `SimPageState.FirstSeed` is the seed of a sim's first fight. Fight i has this seed + i.
- `SimPageState.DungeonValue` is the picked dungeon as `kept/name`, such as `builtin/Default` or `own/Quick`. It is
  empty for a dungeon not saved yet.
- `SimPageState.Boss` is true when the training dummies are bosses. Ruby's Blessing of the Conqueror counts only then.
- `SimThreads`: on a computer, `Available` is the logical processor count, and a new sim defaults to half of them so the
  rest of the machine keeps the others. The browser app sets both `Available` and `Default` at start from its sim
  workers and the browser's cores. The Sim page keeps the visitor's choice in the browser's storage, over this default.
- The thread count and the last open build in `localStorage` are preferences. The Sim page catches
  `JSDisconnectedException` (the circuit gone), `JSException` (storage refused) and `OperationCanceledException` on
  them and has no user to report to:
  - A failed read of the thread count keeps the default thread count.
  - A failed write of the thread choice keeps the choice for the page's life, and the sim runs with it.
  - A failed read of the last open build, or an unreadable saved profile (`FormatException`), keeps the first new
    build, a working build. `Sim.OpenLastBuildAsync` reads the last build only while `SimPageState.BuildPlaced` and
    `SimPageState.HasBuildEdits` are false.

## Code

- `src/FellowshipSim.UI/Pages/SimPageState.cs`: `SimPageState.TargetError`, `SimPageState.SetTargetError`,
  `SimPageState.FirstSeed`, `SimPageState.DungeonValue`, `SimPageState.Boss`
- `src/FellowshipSim.UI/Pages/Sim.razor`: `Sim.OpenLastBuildAsync`, `Sim.SetThreadsAsync`
- `src/FellowshipSim.UI/Services/SimThreads.cs`: `SimThreads.Available`, `SimThreads.Default`
