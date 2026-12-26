namespace FellowshipSim.Engine.Ranking;

public readonly record struct RelicIds(int First, int Second)
{
    public static RelicIds Of(int itemId) => new(0, itemId);

    public static RelicIds operator +(RelicIds left, RelicIds right)
    {
        if (right == default) return left;
        if (left == default) return right;
        if (left.First != 0 || right.First != 0) throw new InvalidOperationException("A combination has two relics at most");
        return new(Math.Min(left.Second, right.Second), Math.Max(left.Second, right.Second));
    }
}
