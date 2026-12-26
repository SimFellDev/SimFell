using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Ranking;

public sealed record BagPicks(IReadOnlySet<int> LeftOut, IReadOnlySet<GearSlot> Locked)
{
    public static BagPicks Every { get; } = new(new HashSet<int>(), new HashSet<GearSlot>());

    public BagSelection SelectionOf(CharacterBuild build, int maxLegendaries) =>
        BagSelection.For(build.WearingWholeGear(), LeftOut, Locked, maxLegendaries);
}
