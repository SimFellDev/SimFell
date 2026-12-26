namespace FellowshipSim.Engine.Ranking;

public readonly record struct LegendaryIds(int First, int Second, int Third)
{
    public const int Most = 3;

    public int Count => (First == 0 ? 0 : 1) + (Second == 0 ? 0 : 1) + (Third == 0 ? 0 : 1);

    public static LegendaryIds Of(int itemId) => new(itemId, 0, 0);

    public static LegendaryIds operator +(LegendaryIds left, LegendaryIds right)
    {
        if (right == default) return left;
        if (left == default) return right;
        int[] ids = [.. new[] { left.First, left.Second, left.Third, right.First, right.Second, right.Third }.Where(id => id != 0).Order()];
        if (ids.Length > Most) throw new InvalidOperationException($"A combination has {ids.Length} Legendaries, and its key holds {Most}");
        return new(ids[0], ids[1], ids.ElementAtOrDefault(Most - 1));
    }
}
