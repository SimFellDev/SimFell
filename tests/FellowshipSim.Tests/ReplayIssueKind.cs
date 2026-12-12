using FellowshipSim.Engine.Replay;

namespace FellowshipSim.Tests;

internal readonly record struct ReplayIssueKind(IssueCategory Category, string? Subject);
