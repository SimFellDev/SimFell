using FellowshipSim.Core.APL;

namespace FellowshipSim.Engine.Simc;

public sealed record SimcCheck(IReadOnlyList<AplTokenSpan> Tokens, AplExpressionCheck? ActionList, IReadOnlyList<SimProfileProblem> Problems);
