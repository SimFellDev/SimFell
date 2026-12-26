using FellowshipSim.Core.APL;

namespace FellowshipSim.Engine.Simc;

public sealed record SimcCheck(IReadOnlyList<AplTokenSpan> Tokens, IReadOnlyList<AplExpressionCheck> ActionLists, IReadOnlyList<SimProfileProblem> Problems);
