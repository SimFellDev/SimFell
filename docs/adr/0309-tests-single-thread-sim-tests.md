# 0309. Sim tests that compare results or share one hero run on one thread

Status: Accepted

## Context

- A sim on several threads merges the threads' totals in the order the threads finish. The mean and the standard deviation
  of such a run differ in their last digits from run to run, so a comparison of two results' JSON fails.
- A `MonteCarloSimulator` built with a factory returning one hero instance builds a single hero. Parallel iterations would
  share that hero.
- A browser run's chunks come back from web workers in any order: a slow worker can return the first chunk last.

## Decision

- `RemoteSimEngineTests.A_Sim_Has_The_Engines_Result_And_Its_Progress` and
  `SimEngineContractTests.A_Sim_Request_From_Json_Has_The_Result_Of_The_Request` run with
  `SimSettings.DegreeOfParallelism` 1, and compare the result JSON of two runs.
- `RimeTalentSmokeTests.Run` and `TariqTalentSmokeTests.Run` give `MonteCarloSimulator` a factory returning the one hero
  they build, and run with `degreeOfParallelism` 1.
- `TargetErrorTests.The_Page_Ends_A_Browser_Run_At_The_Same_Chunk_Whatever_Order_Chunks_Finish` adds the chunks to
  `SimChunkProgress` last first. The run's result chunks equal those of the chunks in order.

## Code

- `tests/FellowshipSim.Tests/RemoteSimEngineTests.cs`: `RemoteSimEngineTests.A_Sim_Has_The_Engines_Result_And_Its_Progress`
- `tests/FellowshipSim.Tests/SimEngineContractTests.cs`:
  `SimEngineContractTests.A_Sim_Request_From_Json_Has_The_Result_Of_The_Request`
- `tests/FellowshipSim.Tests/RimeTalentSmokeTests.cs`: `RimeTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/TariqTalentSmokeTests.cs`: `TariqTalentSmokeTests.Run`
- `tests/FellowshipSim.Tests/TargetErrorTests.cs`:
  `TargetErrorTests.The_Page_Ends_A_Browser_Run_At_The_Same_Chunk_Whatever_Order_Chunks_Finish`
