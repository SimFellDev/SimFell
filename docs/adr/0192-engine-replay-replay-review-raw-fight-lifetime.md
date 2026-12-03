# 0192. Raw fight lifetime in a replay review

Status: Accepted

## Context

A replay review runs in a browser worker, and a .NET runtime's memory there never shrinks. The raw fight is large, and
the replay needs only the replay script built from it.

## Decision

- `ReplayReview.Run(ReadOnlyMemory<byte>, ...)` builds the player's replay script from the raw fight's UTF-8 JSON,
  replays it and renders the review. Its cancellation token stops it between steps with an
  `OperationCanceledException`. A raw fight that is not a JSON object throws `ArgumentException`.
- `ReplayReview.Run(RawFightHolder, ...)` takes the raw fight from the holder, and the script's build empties the
  holder. No reference keeps the raw fight through the replay.
- `ReplayReview.ScriptJson` holds the raw fight in its own frame alone, so the raw fight is free for collection once the
  script is built.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayReview.cs`: `ReplayReview.Run`, `ReplayReview.ScriptJson`
- `src/FellowshipSim.Engine/Replay/RawFightHolder.cs`: `RawFightHolder`
