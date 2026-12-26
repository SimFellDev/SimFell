namespace FellowshipSim.Engine.Ranking;

public sealed record SampleRequest(BagRequest Bag, int Count, int MostOfACombination = int.MaxValue);
