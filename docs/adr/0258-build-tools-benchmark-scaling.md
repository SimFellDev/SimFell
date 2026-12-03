# 0258. Scaling orders processors from Windows CPU sets and stops a run past 8 GB

Status: Accepted

## Context

A fight that leaks state into the next grows its working set without bound. The child process of a core count can exit
between the wait and the read of its working set. Windows reports each logical processor's core and efficiency class in
`SYSTEM_CPU_SET_INFORMATION` records.

## Decision

- `Scaling` reads the child process's `WorkingSet64` in a `try` block.
- `Scaling.WorkingSetLimitBytes` is 8,000,000,000. A run whose working set passes it stops.
- `Scaling.ProcessorOrder` orders logical processors from the Windows CPU sets: one logical processor of each
  performance core first, then one of each efficiency core, then the second logical processor of each core. Other
  systems take 0, 1, 2 and so on.
- `Scaling.ProcessorOrder` reads each `SYSTEM_CPU_SET_INFORMATION` record with `Marshal` at fixed byte offsets:
  `LogicalProcessorIndex` at 14, `CoreIndex` at 15, `EfficiencyClass` at 18.

## Code

- `benchmarks/FellowshipSim.Benchmarks/Scaling.cs`: `Scaling.Run`, `Scaling.WorkingSetLimitBytes`,
  `Scaling.ProcessorOrder`
