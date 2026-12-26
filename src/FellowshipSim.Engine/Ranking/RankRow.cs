namespace FellowshipSim.Engine.Ranking;

public sealed record RankRow(int? CandidateId, double Mean, double Margin, int Fights, int LastStage);
