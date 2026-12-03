namespace FellowshipSim.Core.APL;

public sealed record AplDoc(string Label, string Description);

public sealed record AplDescribed<T>(AplDoc Doc, T Value);
