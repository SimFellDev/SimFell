using FellowshipSim.Core.APL;

namespace FellowshipSim.UI.Apl;

public sealed record CheckedText(string Text, AplExpressionCheck? Check);
