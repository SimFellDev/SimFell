# 0235. VisitorJobs.Changed is handled through InvokeAsync

Status: Accepted

## Context

`VisitorJobs.Changed` is raised on a job thread or on the caller's thread.

## Decision

A Blazor component handles `VisitorJobs.Changed` through `InvokeAsync`.

## Code

- `src/FellowshipSim.UI/Services/VisitorJobs.cs`: `VisitorJobs.Changed`
