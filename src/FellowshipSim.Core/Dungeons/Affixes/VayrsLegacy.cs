namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 4: "Enemies have learned New Abilities." The affix has no effect and no ability of its own. The abilities are
/// creature slots gated by the difficulty (<c>DifficultyUnlocked</c>), which a creature's slots have.
/// </summary>
public sealed partial class VayrsLegacy : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
