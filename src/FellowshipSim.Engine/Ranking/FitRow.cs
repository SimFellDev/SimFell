using System.Runtime.Intrinsics;

namespace FellowshipSim.Engine.Ranking;

internal readonly record struct FitRow(Vector256<int> Axes, CandidateIdentity Identity, double Value, double Margin);
