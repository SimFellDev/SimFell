namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 14: "Periodically, burning meteors crash down on heroes, splitting up into fragments that damage and
/// stun on impact." The class names the affix for a dungeon's <c>affixes</c> line and the dungeon import
/// (<c>DungeonReader</c>).
/// </summary>
public sealed partial class MeteorRain : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
