namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 6: "Dungeons have a Time Limit." Its effect 20 changes no enemy, damage or healing. The limit is the dungeon
/// text's <c>time_limit</c>.
/// </summary>
public sealed partial class AshasRegret : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
