namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 10: "Non-boss enemies deal 10% more damage and have 10% more health." The class names the affix for a
/// dungeon's <c>affixes</c> line and the dungeon import (<c>DungeonReader</c>).
/// </summary>
public sealed partial class Challenge : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
