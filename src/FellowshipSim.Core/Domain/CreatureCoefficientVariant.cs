namespace FellowshipSim.Core.Domain;

/// <summary>A coefficient of a hit's effect that the hit does not use: the tuning key it is under (<c>UnsoakedStrengthCoefficient</c>) and its value.</summary>
public sealed record CreatureCoefficientVariant(string Key, double Value);
