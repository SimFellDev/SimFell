namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 8: "Blood Shards erupt from dying enemies, dealing 0.7% of their maximum health in damage to all
/// heroes." The class names the affix for a dungeon's <c>affixes</c> line and the dungeon import
/// (<c>DungeonReader</c>).
/// </summary>
public sealed partial class BloodShards : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
