namespace FellowshipSim.Engine.Ranking;

public sealed record PickRequest(BagRequest Bag, RankMeasure Measure, IReadOnlyList<ScreenRow> Rows, int MostPicks, double LeastError = 0);
