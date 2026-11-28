namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 11: "Periodically, one hero is afflicted by an icy curse. After 5 seconds the curse erupts, dealing
/// magic damage to all heroes within the radius and rooting them for 3 seconds." The class names the affix for a
/// dungeon's <c>affixes</c> line and the dungeon import (<c>DungeonReader</c>).
/// </summary>
public sealed partial class BindingIce : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
