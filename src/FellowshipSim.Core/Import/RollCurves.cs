namespace FellowshipSim.Core.Import;

public sealed record RollCurves(RewardCurve Low, RewardCurve High)
{
    public RollItemLevels At(int difficulty) => new(Low.WholeAt(difficulty), High.WholeAt(difficulty));
}
