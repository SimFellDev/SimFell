namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 12: "Several enemies in each dungeon are empowered, gaining +100% Health and +150% Power." The class
/// names the affix for a dungeon's <c>affixes</c> line and the dungeon import (<c>DungeonReader</c>).
/// </summary>
public sealed partial class EmpoweredMinions : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
