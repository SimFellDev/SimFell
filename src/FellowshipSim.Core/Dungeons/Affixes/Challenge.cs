namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class Challenge : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    internal override void Begin(AffixRun run) { }
}
