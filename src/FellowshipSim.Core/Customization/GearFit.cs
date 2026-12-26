namespace FellowshipSim.Core.Customization;

public static class GearFit
{
    public static IReadOnlyList<EnchantSlot> Kinds { get; } =
        [EnchantSlot.Aspects, EnchantSlot.Sigils, EnchantSlot.Glyphs, EnchantSlot.StatEnchants, EnchantSlot.Gems];

    private static readonly int StatEnchants = IndexOf(EnchantSlot.StatEnchants);

    private readonly record struct HighRated(int Count, int Rating);

    public static int GearLimit(EnchantSlot kind, GearCapacity capacity) => capacity.Groups.Sum(g => g.Limit(kind));

    public static int WeaponLimit(EnchantSlot kind, GearCapacity capacity) => !capacity.Weapon ? 0 : kind switch
    {
        EnchantSlot.Aspects => EnchantSlots.WeaponAspects,
        EnchantSlot.Sigils => EnchantSlots.WeaponSigils,
        EnchantSlot.StatEnchants => EnchantSlots.WeaponStatEnchants,
        _ => 0,
    };

    public static bool Fits(Func<EnchantSlot, int> used, GearCapacity capacity, Func<EnchantSlot, int>? distinct = null) =>
        Overflow(used, capacity, distinct) == 0;

    public static int Overflow(Func<EnchantSlot, int> used, GearCapacity capacity, Func<EnchantSlot, int>? distinct = null) =>
        Overflow(Kinds.Select(used).ToArray(), capacity, Distinct(distinct));

    public static int Room(EnchantSlot kind, Func<EnchantSlot, int> used, GearCapacity capacity, Func<EnchantSlot, int>? distinct = null, bool another = true)
    {
        var counts = Kinds.Select(used).ToArray();
        var different = Distinct(distinct);
        var kindIndex = IndexOf(kind);
        var most = GearLimit(kind, capacity) + WeaponLimit(kind, capacity) - counts[kindIndex];
        var room = 0;
        while (room < most)
        {
            counts[kindIndex]++;
            if (another && room == 0) different[kindIndex]++;
            if (Overflow(counts, capacity, different) > 0) break;
            room++;
        }
        return room;
    }

    public static int StatEnchantRating(Func<EnchantSlot, int> used, GearCapacity capacity, Func<EnchantSlot, int> distinct)
    {
        var counts = Kinds.Select(used).ToArray();
        var enchants = counts[StatEnchants];
        IReadOnlyList<int> ratings = [.. capacity.Groups.Select(g => g.StatEnchantRating).Append(capacity.WeaponStatEnchantRating).Where(r => r > 0).Distinct().Order()];
        if (ratings.Count == 0) return enchants * EnchantSlots.RatingPerStatEnchant;
        var total = enchants * ratings[0];
        if (enchants == 0 || ratings.Count == 1) return total;
        var different = Distinct(distinct);
        var overflow = Overflow(counts, capacity, different);
        for (var i = 1; i < ratings.Count; i++)
        {
            var fewest = 0;
            var most = enchants;
            while (fewest < most)
            {
                var middle = (fewest + most + 1) / 2;
                if (Overflow(counts, capacity, different, new HighRated(middle, ratings[i])) <= overflow) fewest = middle;
                else most = middle - 1;
            }
            total += fewest * (ratings[i] - ratings[i - 1]);
        }
        return total;
    }

    private static int[] Distinct(Func<EnchantSlot, int>? distinct) =>
        Kinds.Select(k => distinct?.Invoke(k) ?? int.MaxValue / 2).ToArray();

    private static int IndexOf(EnchantSlot kind)
    {
        for (var i = 0; i < Kinds.Count; i++)
        {
            if (Kinds[i] == kind) return i;
        }
        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Protective enchants are not on gear.");
    }

    private const int Source = 0, FirstKind = 1;

    private static int Overflow(int[] counts, GearCapacity capacity, int[] distinct, HighRated highRated = default)
    {
        var groups = capacity.Groups;
        var highNode = FirstKind + Kinds.Count;
        var firstEntry = highNode + 1;
        var treeEntry = firstEntry + groups.Count;
        var firstGroup = treeEntry + 1;
        var tree = firstGroup + groups.Count;
        var sink = tree + 1;
        var edges = new int[sink + 1, sink + 1];
        for (var i = 0; i < Kinds.Count; i++)
        {
            var kind = Kinds[i];
            var node = FirstKind + i;
            edges[Source, node] = counts[i];
            var treeLimit = Math.Min(WeaponLimit(kind, capacity), distinct[i]);
            if (i != StatEnchants)
            {
                for (var group = 0; group < groups.Count; group++) edges[node, firstGroup + group] = groups[group].Limit(kind);
                edges[node, tree] = treeLimit;
                continue;
            }
            edges[Source, node] -= highRated.Count;
            edges[Source, highNode] = highRated.Count;
            for (var group = 0; group < groups.Count; group++)
            {
                var limit = groups[group].Limit(kind);
                edges[node, firstEntry + group] = limit;
                if (groups[group].StatEnchantRating >= highRated.Rating) edges[highNode, firstEntry + group] = limit;
                edges[firstEntry + group, firstGroup + group] = limit;
            }
            edges[node, treeEntry] = treeLimit;
            if (capacity.WeaponStatEnchantRating >= highRated.Rating) edges[highNode, treeEntry] = treeLimit;
            edges[treeEntry, tree] = treeLimit;
        }
        for (var group = 0; group < groups.Count; group++) edges[firstGroup + group, sink] = groups[group].Slots;
        edges[tree, sink] = EnchantSlots.WeaponTotal(capacity);
        return counts.Sum() - MaxFlow(edges);
    }

    private static int MaxFlow(int[,] capacity)
    {
        var nodes = capacity.GetLength(0);
        var sink = nodes - 1;
        var flow = 0;
        var from = new int[nodes];
        while (true)
        {
            Array.Fill(from, -1);
            from[Source] = Source;
            var queue = new Queue<int>([Source]);
            while (queue.Count > 0 && from[sink] < 0)
            {
                var node = queue.Dequeue();
                for (var next = 0; next < nodes; next++)
                {
                    if (from[next] >= 0 || capacity[node, next] <= 0) continue;
                    from[next] = node;
                    queue.Enqueue(next);
                }
            }
            if (from[sink] < 0) return flow;
            var push = int.MaxValue;
            for (var node = sink; node != Source; node = from[node]) push = Math.Min(push, capacity[from[node], node]);
            for (var node = sink; node != Source; node = from[node])
            {
                capacity[from[node], node] -= push;
                capacity[node, from[node]] += push;
            }
            flow += push;
        }
    }
}
