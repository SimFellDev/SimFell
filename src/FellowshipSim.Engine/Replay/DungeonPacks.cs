using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

public static class DungeonPacks
{
    public const double Spacing = 1200;

    public static int[] Of(IReadOnlyList<CodexPlacement> placements)
    {
        var pack = new int[placements.Count];
        Array.Fill(pack, -1);
        var packs = 0;
        var patrols = new Dictionary<int, int>();
        for (var i = 0; i < placements.Count; i++)
        {
            if (pack[i] >= 0) continue;
            if (placements[i].Patrol is { } patrol)
            {
                if (!patrols.TryGetValue(patrol, out var patrolPack)) patrols[patrol] = patrolPack = packs++;
                pack[i] = patrolPack;
                continue;
            }
            pack[i] = packs;
            var open = new Stack<int>([i]);
            while (open.Count > 0)
            {
                var at = placements[open.Pop()];
                for (var j = 0; j < placements.Count; j++)
                {
                    if (pack[j] >= 0 || placements[j].Patrol != null) continue;
                    if (Distance(placements[j].PositionX, placements[j].PositionY, at.PositionX, at.PositionY) > Spacing) continue;
                    pack[j] = packs;
                    open.Push(j);
                }
            }
            packs++;
        }
        return pack;
    }

    public static double Distance(double fromX, double fromY, double toX, double toY) => Math.Sqrt((fromX - toX) * (fromX - toX) + (fromY - toY) * (fromY - toY));
}
