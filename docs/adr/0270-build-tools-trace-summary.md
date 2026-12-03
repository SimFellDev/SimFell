# 0270. TraceSummary attributes samples by full method name

Status: Accepted

## Context

The runtime emits one `GCAllocationTick` sample per about 100 KB allocated, so allocation figures from a `dotnet-trace`
`.nettrace` file are sampled. A closure's method name has its method inside it (`<ApplyDamage>g__Land`). A closure type
name such as `<>c__DisplayClass62_0` does not name its class. `AplAction.Execute` is in the action list namespace.

## Decision

- `TraceSummary.cs` reads `GCAllocationTick` samples from a `.nettrace` file.
- Stage patterns match the full method name, so a closure counts with its method.
- A sample belongs to the innermost matching frame's stage ("innermost"). "inclusive" counts every sample with a frame of
  the stage anywhere on its stack.
- The Casting stage is first in the stage list, ahead of the action list stage.
- Allocations go to the nearest FellowshipSim method on the stack.

## Code

- `benchmarks/TraceSummary.cs`
