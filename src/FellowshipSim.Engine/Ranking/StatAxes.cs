using System.Runtime.Intrinsics;

namespace FellowshipSim.Engine.Ranking;

internal static class StatAxes
{
    public const int Count = 7;

    public static Vector256<int> Of(CombinationKey key) => Vector256.Create(
        key.Stats.Stamina, key.Stats.Primary, key.Stats.Crit, key.Stats.Expertise, key.Stats.Haste, key.Stats.Spirit, key.Armor, 0);
}
