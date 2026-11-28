namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 15: "Non-boss enemies have 30% increased Maximum Health." The class names the affix for a dungeon's
/// <c>affixes</c> line and the dungeon import (<c>DungeonReader</c>).
/// </summary>
public sealed partial class StoneSkin : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
