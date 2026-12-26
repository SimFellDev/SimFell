namespace FellowshipSim.Engine.Ranking;

internal sealed class AxisRange
{
    private int _lowest = int.MaxValue;
    private int _highest = int.MinValue;

    public int LowestAt { get; private set; }

    public int HighestAt { get; private set; }

    public bool Varies => _highest > _lowest;

    public void Add(int at, int value)
    {
        if (value < _lowest) (_lowest, LowestAt) = (value, at);
        if (value > _highest) (_highest, HighestAt) = (value, at);
    }
}
