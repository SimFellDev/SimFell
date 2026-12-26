namespace FellowshipSim.Engine.Ranking;

public sealed record RankRow(int? CandidateId, double Mean, double Margin, int Fights, int LastStage, double? GainMargin = null, double? BestMargin = null,
    RankPrecision? Precision = null, MeasuredMean? Dps = null, MeasuredMean? Survival = null);
