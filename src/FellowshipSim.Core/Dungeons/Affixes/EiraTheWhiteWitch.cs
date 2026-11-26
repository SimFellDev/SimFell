namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>Dungeon affix 22: an optional miniboss and its boon. The run's enemies are unchanged.</summary>
public sealed partial class EiraTheWhiteWitch : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
