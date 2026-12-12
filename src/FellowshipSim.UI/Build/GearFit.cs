namespace FellowshipSim.UI.Build;

public static class GearFit
{
    public static IReadOnlyList<EnchantSlot> Kinds { get; } =
        [EnchantSlot.Aspects, EnchantSlot.Sigils, EnchantSlot.Glyphs, EnchantSlot.StatEnchants, EnchantSlot.Gems];

    public static int GearLimit(EnchantSlot kind) =>
        EnchantSlots.MostOfAKindPerPiece * (TakesOtherPieces(kind) ? EnchantSlots.ArmorPieces + EnchantSlots.OtherPieces : EnchantSlots.ArmorPieces);

    public static int WeaponLimit(EnchantSlot kind, bool weapon) => !weapon ? 0 : kind switch
    {
        EnchantSlot.Aspects => EnchantSlots.WeaponAspects,
        EnchantSlot.Sigils => EnchantSlots.WeaponSigils,
        EnchantSlot.StatEnchants => EnchantSlots.WeaponStatEnchants,
        _ => 0,
    };

    public static bool Fits(Func<EnchantSlot, int> used, bool weapon, Func<EnchantSlot, int>? distinct = null) =>
        Fits(Kinds.Select(used).ToArray(), weapon, Distinct(distinct));

    public static int Room(EnchantSlot kind, Func<EnchantSlot, int> used, bool weapon, Func<EnchantSlot, int>? distinct = null, bool another = true)
    {
        var counts = Kinds.Select(used).ToArray();
        var different = Distinct(distinct);
        var kindIndex = IndexOf(kind);
        var most = GearLimit(kind) + WeaponLimit(kind, weapon) - counts[kindIndex];
        var room = 0;
        while (room < most)
        {
            counts[kindIndex]++;
            if (another && room == 0) different[kindIndex]++;
            if (!Fits(counts, weapon, different)) break;
            room++;
        }
        return room;
    }

    private static int[] Distinct(Func<EnchantSlot, int>? distinct) =>
        Kinds.Select(k => distinct?.Invoke(k) ?? int.MaxValue / 2).ToArray();

    private static bool TakesOtherPieces(EnchantSlot kind) => kind is EnchantSlot.StatEnchants or EnchantSlot.Gems;

    private static int IndexOf(EnchantSlot kind)
    {
        for (var i = 0; i < Kinds.Count; i++)
        {
            if (Kinds[i] == kind) return i;
        }
        throw new ArgumentOutOfRangeException(nameof(kind), kind, "Protective enchants are not on gear.");
    }

    private const int Source = 0, Armor = 6, Other = 7, Tree = 8, Sink = 9, Nodes = 10;

    private static bool Fits(int[] counts, bool weapon, int[] distinct)
    {
        var capacity = new int[Nodes, Nodes];
        var per = EnchantSlots.MostOfAKindPerPiece;
        for (var i = 0; i < Kinds.Count; i++)
        {
            var kind = Kinds[i];
            capacity[Source, 1 + i] = counts[i];
            capacity[1 + i, Armor] = per * EnchantSlots.ArmorPieces;
            if (TakesOtherPieces(kind)) capacity[1 + i, Other] = per * EnchantSlots.OtherPieces;
            capacity[1 + i, Tree] = Math.Min(WeaponLimit(kind, weapon), distinct[i]);
        }
        capacity[Armor, Sink] = EnchantSlots.SlotsPerPiece * EnchantSlots.ArmorPieces;
        capacity[Other, Sink] = EnchantSlots.SlotsPerPiece * EnchantSlots.OtherPieces;
        capacity[Tree, Sink] = Kinds.Sum(k => WeaponLimit(k, weapon));
        return MaxFlow(capacity) == counts.Sum();
    }

    private static int MaxFlow(int[,] capacity)
    {
        var flow = 0;
        var from = new int[Nodes];
        while (true)
        {
            Array.Fill(from, -1);
            from[Source] = Source;
            var queue = new Queue<int>([Source]);
            while (queue.Count > 0 && from[Sink] < 0)
            {
                var node = queue.Dequeue();
                for (var next = 0; next < Nodes; next++)
                {
                    if (from[next] >= 0 || capacity[node, next] <= 0) continue;
                    from[next] = node;
                    queue.Enqueue(next);
                }
            }
            if (from[Sink] < 0) return flow;
            var push = int.MaxValue;
            for (var node = Sink; node != Source; node = from[node]) push = Math.Min(push, capacity[from[node], node]);
            for (var node = Sink; node != Source; node = from[node])
            {
                capacity[from[node], node] -= push;
                capacity[node, from[node]] += push;
            }
            flow += push;
        }
    }
}
